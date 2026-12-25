#!/usr/bin/env python3
"""
Parity check: the replay engine (C#, streaming) against this folder's pandas
backtester (backtest.py, vectorised), over the whole dataset.

For every configuration in parity_matrix.json and every pair, both sides
produce a ledger: one line per trade, carrying the rounded numbers and the
IEEE-754 bit patterns of the unrounded ones. The check passes only if the two
ledgers of every pair are the same bytes. Since each line holds the bits of
every number in the trade, "the same bytes" means every trade agrees to the
last bit, in the same order, with none missing and none extra.

    python parity.py                    # reference vs engine, all configurations
    python parity.py --config default   # one configuration (repeatable)
    python parity.py --write-golden     # also record the reference digests in parity_golden.json
    python parity.py --level signals    # compare candles, indicators and desired positions instead

parity_golden.json lets `replay verify` repeat the check in seconds without
Python. It is only as good as the run that wrote it, so --write-golden refuses
to write unless that run found zero mismatches.

The reference takes minutes (it is run once per configuration and pair, in
parallel); the engine takes seconds.
"""
from __future__ import annotations

import argparse
import hashlib
import json
import multiprocessing as mp
import os
import platform
import shutil
import struct
import subprocess
import sys
import tempfile
import time

import numpy as np
import pandas as pd

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import backtest as bt  # noqa: E402

HEADER = ("session,symbol,strategy,direction,entry_time,entry_price,exit_time,exit_price,pips,pnl,"
          "bars_held,exit_reason,entry_price_bits,exit_price_bits,pips_bits,pnl_bits\n")

_FRAMES: dict[str, pd.DataFrame] = {}     # symbol -> its candles, as backtest.load returned them


# ----------------------------------------------------------------------------
# Shared definitions (the engine implements the same ones)
# ----------------------------------------------------------------------------
def dataset_fingerprint(folder: str) -> tuple[str, int]:
    """SHA-256 of the lines "<sha256 of file>  <file name>\\n" for the folder's
    *.csv files in name order: what `sha256sum` prints for them, hashed again."""
    names = sorted(n for n in os.listdir(folder) if n.endswith(".csv"))
    manifest = hashlib.sha256()
    for name in names:
        with open(os.path.join(folder, name), "rb") as f:
            manifest.update(f"{hashlib.sha256(f.read()).hexdigest()}  {name}\n".encode())
    return manifest.hexdigest(), len(names)


def combine(digests_in_symbol_order: list[str]) -> str:
    """A configuration's fingerprint: SHA-256 over its pair-ledger digests."""
    return hashlib.sha256(b"".join(bytes.fromhex(d) for d in digests_in_symbol_order)).hexdigest()


def to_config(entry: dict, folder: str) -> bt.Config:
    return bt.Config(
        csv=folder, out="", day=None,
        units=float(entry.get("units", 10000)),
        stop_pips=entry.get("stop_pips"), target_pips=entry.get("target_pips"),
        min_hold=int(entry.get("min_hold", 0)), cooldown=int(entry.get("cooldown", 0)),
        max_spread_pips=entry.get("max_spread_pips"), trail_pips=entry.get("trail_pips"),
        assumed_spread_pips=entry.get("assumed_spread_pips"),
        timeframe=int(entry.get("timeframe", 1)), strategy_set=entry.get("strategy_set", "all"),
        continuous=entry.get("mode", "perday") == "continuous",
        flat_gap_hours=entry.get("flat_gap_hours"), flatten_eod=bool(entry.get("flatten_eod", True)),
        stop_atr=entry.get("stop_atr"), target_atr=entry.get("target_atr"), trail_atr=entry.get("trail_atr"),
        atr_period=int(entry.get("atr_period", 14)), risk_per_trade=entry.get("risk_per_trade"),
        gap_fills=bool(entry.get("gap_fills", False)), quote_side_exits=bool(entry.get("quote_side_exits", False)),
        no_entry_before_gap=bool(entry.get("no_entry_before_gap", False)),
        entry_hours=tuple(entry["entry_hours"]) if entry.get("entry_hours") else None,
    )


def _bits(x: float) -> str:
    return struct.pack(">d", x).hex()


def _stamp(t) -> str:
    text = str(np.datetime64(t, "us"))
    if not text.endswith(".000000"):
        raise ValueError(f"sub-second timestamp {text}")
    return text[:19]


def ledger_lines(trades: list, continuous: bool) -> list[str]:
    """The reference's trades as ledger lines, in the order it produced them."""
    lines = []
    for t in trades:
        entry = _stamp(t.entry_time)
        session = entry[:10] if continuous else t.session   # a continuous run files a trade under its entry day
        lines.append(
            f"{session},{t.symbol},{t.strategy},{t.direction},{entry},{t.entry_price:.6f},"
            f"{_stamp(t.exit_time)},{t.exit_price:.6f},{t.pips:.2f},{t.pnl:.4f},{t.bars_held},{t.exit_reason},"
            f"{_bits(t.entry_price_raw)},{_bits(t.exit_price_raw)},{_bits(t.pips_raw)},{_bits(t.pnl_raw)}\n")
    return lines


# ----------------------------------------------------------------------------
# Reference side
# ----------------------------------------------------------------------------
def _load_frames(folder: str) -> None:
    cfg = bt.Config(csv=folder, out="", day=None, units=10000, stop_pips=None, target_pips=None)
    df = bt.load(cfg)
    for symbol, frame in df.groupby("Symbol"):
        _FRAMES[symbol] = frame


def _reference_task(task):
    entry, symbol, folder, keep_dir = task
    if not _FRAMES:
        _load_frames(folder)
    started = time.time()
    cfg = to_config(entry, folder)
    trades = bt.simulate(cfg, _FRAMES[symbol])
    text = (HEADER + "".join(ledger_lines(trades, cfg.continuous))).encode()
    if keep_dir:
        os.makedirs(os.path.join(keep_dir, entry["name"]), exist_ok=True)
        with open(os.path.join(keep_dir, entry["name"], symbol + ".csv"), "wb") as f:
            f.write(text)
    return entry["name"], symbol, len(trades), hashlib.sha256(text).hexdigest(), time.time() - started


def run_reference(entries, symbols, folder, jobs, keep_dir=None, quiet=False):
    tasks = [(e, s, folder, keep_dir) for e in entries for s in symbols]
    # Longest first, so the pool stays busy to the end.
    weight = lambda t: (71 if t[0].get("strategy_set") == "sweep" else 30) / int(t[0].get("timeframe", 1))
    tasks.sort(key=weight, reverse=True)
    try:
        ctx = mp.get_context("fork")      # workers inherit the loaded candles
    except ValueError:
        ctx = mp.get_context()            # elsewhere each worker loads its own copy
    results: dict[str, dict[str, tuple[int, str]]] = {e["name"]: {} for e in entries}
    cpu = 0.0
    with ctx.Pool(jobs) as pool:
        for done, (name, symbol, count, digest, seconds) in enumerate(
                pool.imap_unordered(_reference_task, tasks), 1):
            results[name][symbol] = (count, digest)
            cpu += seconds
            if not quiet and (done % 10 == 0 or done == len(tasks)):
                print(f"  reference: {done}/{len(tasks)} pair ledgers", flush=True)
    return results, cpu


# ----------------------------------------------------------------------------
# Engine side
# ----------------------------------------------------------------------------
def find_engine(explicit: str | None) -> list[str]:
    dotnet = os.environ.get("DOTNET") or shutil.which("dotnet")
    if not dotnet:
        sys.exit("dotnet not found: put it on PATH or set DOTNET to the executable.")
    dll = explicit or os.path.join(HERE, "..", "ReplayCli", "bin", "Release", "net8.0", "replay.dll")
    if not os.path.exists(dll):
        project = os.path.join(HERE, "..", "ReplayCli", "ReplayCli.csproj")
        print("building the replay engine ...", flush=True)
        subprocess.run([dotnet, "build", "-c", "Release", "--nologo", "-v", "q", project], check=True)
    return [dotnet, dll]


def run_engine(engine, folder, matrix_path, names, ledger_dir=None):
    with tempfile.TemporaryDirectory() as tmp:
        out = os.path.join(tmp, "engine.json")
        cmd = engine + ["run", "--data", folder, "--matrix", matrix_path, "--json", out]
        for n in names:
            cmd += ["--config", n]
        if ledger_dir:
            cmd += ["--ledger-dir", ledger_dir]
        started = time.time()
        subprocess.run(cmd, check=True, stdout=subprocess.DEVNULL)
        wall = time.time() - started
        with open(out) as f:
            return json.load(f), wall


# ----------------------------------------------------------------------------
# Trade-level comparison
# ----------------------------------------------------------------------------
def diff_ledgers(ref_path: str, eng_path: str, show: int = 3) -> int:
    """Count trades present in one ledger and not the other, and show the first few."""
    with open(ref_path) as f:
        ref = f.readlines()[1:]
    with open(eng_path) as f:
        eng = f.readlines()[1:]
    key = lambda line: tuple(line.split(",")[:5])   # session, symbol, strategy, direction, entry time
    ref_by, eng_by = {key(l): l for l in ref}, {key(l): l for l in eng}
    wrong = [k for k in ref_by if eng_by.get(k) != ref_by[k]] + [k for k in eng_by if k not in ref_by]
    for k in sorted(wrong)[:show]:
        print("      reference:", ref_by.get(k, "(no such trade)\n"), end="")
        print("      engine:   ", eng_by.get(k, "(no such trade)\n"), end="")
    if not wrong and ref != eng:
        print("      same trades in a different order")
        return 1
    return len(wrong)


def check_trades(args) -> int:
    with open(args.matrix) as f:
        matrix = json.load(f)
    entries = [e for e in matrix["configs"] if not args.config or e["name"] in args.config]
    unknown = set(args.config or []) - {e["name"] for e in entries}
    if unknown:
        sys.exit(f"no such configuration: {', '.join(sorted(unknown))}")
    names = [e["name"] for e in entries]

    data_hash, files = dataset_fingerprint(args.data)
    engine = find_engine(args.engine)
    eng, eng_wall = run_engine(engine, args.data, args.matrix, names)
    if eng["dataset"]["fingerprint"] != data_hash:
        sys.exit("the engine and this script disagree about the dataset fingerprint")
    symbols = eng["dataset"]["symbols"]
    print(f"dataset   {len(symbols)} pairs, {eng['dataset']['sessions']} sessions, {eng['dataset']['bars']:,} candles "
          f"in {files} files\n          sha256 {data_hash}")
    print(f"engine    {sum(c['trades'] for c in eng['configs'].values()):,} trades in {eng_wall:.1f} s "
          f"(process wall time, {eng['timing']['threads']} threads)")

    started = time.time()
    _load_frames(args.data)
    if sorted(_FRAMES) != symbols:
        sys.exit("the engine and the reference disagree about which pairs the data holds")
    ref, ref_cpu = run_reference(entries, symbols, args.data, args.jobs)
    ref_wall = time.time() - started
    print(f"reference {sum(c for r in ref.values() for c, _ in r.values()):,} trades in {ref_wall:.0f} s wall, "
          f"{ref_cpu:.0f} s of CPU ({args.jobs} processes)")

    print(f"\n{'configuration':<26}{'engine':>12}{'reference':>12}  {'pair ledgers':<14}fingerprint")
    mismatched, total, bad_pairs = 0, 0, []
    golden_configs = {}
    for e in entries:
        name = e["name"]
        eng_symbols = eng["configs"][name]["symbols"]
        equal = [s for s in symbols if (eng_symbols[s]["trades"], eng_symbols[s]["digest"]) == ref[name][s]]
        bad_pairs += [(e, s) for s in symbols if s not in equal]
        ref_trades = sum(ref[name][s][0] for s in symbols)
        ref_fingerprint = combine([ref[name][s][1] for s in symbols])
        same = len(equal) == len(symbols) and ref_fingerprint == eng["configs"][name]["fingerprint"]
        total += ref_trades
        print(f"{name:<26}{eng['configs'][name]['trades']:>12,}{ref_trades:>12,}  "
              f"{f'{len(equal)}/{len(symbols)} equal':<14}{'match' if same else 'MISMATCH'}")
        golden_configs[name] = {
            "trades": ref_trades, "fingerprint": ref_fingerprint,
            "symbols": {s: {"trades": ref[name][s][0], "digest": ref[name][s][1]} for s in symbols},
        }

    if bad_pairs:
        # Write both ledgers for the pairs that differ and count the trades that do.
        work = tempfile.mkdtemp(prefix="parity-")
        bad_entries = [e for e in entries if any(b[0] is e for b in bad_pairs)]
        run_engine(engine, args.data, args.matrix, [e["name"] for e in bad_entries], os.path.join(work, "engine"))
        for e, s in bad_pairs:
            _reference_task((e, s, args.data, os.path.join(work, "reference")))
            print(f"\n  {e['name']} / {s}:")
            mismatched += diff_ledgers(os.path.join(work, "reference", e["name"], s + ".csv"),
                                       os.path.join(work, "engine", e["name"], s + ".csv"))
        print(f"\n  both ledgers of each differing pair are in {work}")

    ledgers = len(entries) * len(symbols)
    print()
    if mismatched or bad_pairs:
        print(f"PARITY    FAILED: {len(bad_pairs)} of {ledgers} pair ledgers differ; {mismatched:,} mismatched trades")
        return 1
    print(f"PARITY    {ledgers} of {ledgers} pair ledgers byte-identical: 0 mismatched trades in {total:,}")

    if args.write_golden:
        golden = {
            "about": "Ledger digests produced by backtest.py (the reference). Written by parity.py "
                     "--write-golden after a run with zero mismatches; checked by `replay verify`.",
            "dataset": {"folder": os.path.basename(os.path.normpath(args.data)), "fingerprint": data_hash,
                        "files": files, "bars": eng["dataset"]["bars"], "pairs": len(symbols),
                        "sessions": eng["dataset"]["sessions"]},
            "reference": {"python": platform.python_version(), "pandas": pd.__version__, "numpy": np.__version__,
                          "machine": platform.machine(), "system": platform.system()},
            "trades": total,
            "configs": golden_configs,
        }
        with open(args.golden, "w") as f:
            json.dump(golden, f, indent=1)
            f.write("\n")
        print(f"wrote     {args.golden}")
    return 0


# ----------------------------------------------------------------------------
# Signal-level comparison: candles, indicators, desired positions
# ----------------------------------------------------------------------------
def _split_args(text: str) -> list[str]:
    parts, depth, start = [], 0, 0
    for i, ch in enumerate(text):
        depth += ch == "("
        depth -= ch == ")"
        if ch == "," and depth == 0:
            parts.append(text[start:i])
            start = i + 1
    return parts + [text[start:]]


def pandas_series(name: str, df: pd.DataFrame, cache: dict) -> pd.Series:
    """Evaluate one of the engine's indicator names ("ema(close,9)",
    "lag(max(high,20),1)", ...) with pandas, the way backtest.py computes it."""
    if name in cache:
        return cache[name]
    sources = {"open": "Opening", "high": "High", "low": "Low", "close": "Closing", "volume": "Volume"}
    if name in sources:
        out = df[sources[name]].astype(float)
    elif name == "tr":
        h, l, pc = df["High"], df["Low"], df["Closing"].shift(1)
        out = pd.concat([(h - l), (h - pc).abs(), (l - pc).abs()], axis=1).max(axis=1)
    elif name == "vwap":
        out = bt.vwap_session(df)
    else:
        fn, rest = name.split("(", 1)
        a = _split_args(rest[:-1])
        x = lambda i=0: pandas_series(a[i], df, cache)
        if fn == "ema":
            out = bt.ema(x(), int(a[1]))
        elif fn == "wilder":
            out = x().ewm(alpha=1 / int(a[1]), adjust=False).mean()
        elif fn == "sma":
            out = x().rolling(int(a[1])).mean()
        elif fn == "std":
            out = x().rolling(int(a[1])).std()
        elif fn == "max":
            out = x().rolling(int(a[1])).max()
        elif fn == "min":
            out = x().rolling(int(a[1])).min()
        elif fn == "lag":
            out = x().shift(int(a[1]))
        elif fn == "sub":
            out = x(0) - x(1)
        elif fn == "rsi":
            out = bt.rsi(df["Closing"], int(a[0]))
        elif fn == "stoch":
            out = bt.stoch_k(df, int(a[0]))
        elif fn == "adx":
            out = bt.adx(df, int(a[0]))
        elif fn == "volratio":
            out = bt.vol_ratio(df, int(a[0]))
        elif fn == "roc":
            out = df["Closing"].pct_change(int(a[0]))
        else:
            raise ValueError(f"no pandas definition for '{name}'")
    cache[name] = out
    return out


def _signal_task(task):
    symbol, folder, dump_dir, index = task
    if not _FRAMES:
        _load_frames(folder)
    columns = index["columns"]
    width = 1 + len(columns)
    raw = np.fromfile(os.path.join(dump_dir, symbol + ".bin"), dtype="<u8").reshape(-1, width)
    strategies = bt.select_strategies(index["strategy_set"])
    continuous, tf = index["mode"] == "continuous", index["timeframe"]
    frame = _FRAMES[symbol]
    groups = [("period", frame)] if continuous else list(frame.groupby("session"))
    runs = index["runs"][symbol]
    if [g[0] for g in groups] != [r["session"] for r in runs]:
        return symbol, {"<sessions>": (1, 1)}
    counts: dict[str, list[int]] = {}
    at = 0
    for (session, sdf), run in zip(groups, runs):
        sdf = sdf.sort_values("DateTimeOpen").reset_index(drop=True)
        if tf > 1:
            sdf = bt.resample_tf(sdf, tf)
        rows = raw[at:at + run["rows"]]
        at += run["rows"]
        cache: dict = {}

        def note(col, expected_bits):
            got = rows[:, 1 + columns.index(col)] if col != "<time>" else rows[:, 0]
            if len(expected_bits) != len(got):
                bad, n = max(len(got), len(expected_bits)), max(len(got), len(expected_bits))
            else:
                e, g = expected_bits.view("<f8"), got.view("<f8")
                differ = expected_bits != got
                if col != "<time>":
                    differ &= ~(np.isnan(e) & np.isnan(g))      # any NaN equals any NaN
                bad, n = int(differ.sum()), len(got)
            c = counts.setdefault(col, [0, 0])
            c[0] += bad
            c[1] += n

        seconds = sdf["DateTimeOpen"].to_numpy().astype("datetime64[s]").astype("<i8").view("<u8")
        note("<time>", seconds)
        as_bits = lambda series: np.ascontiguousarray(series.to_numpy(float)).view("<u8")
        note("bid", as_bits(sdf["Bid"]))
        note("ask", as_bits(sdf["Ask"]))
        for col in columns[2:]:
            if col.startswith("signal:"):
                fn = strategies[col[7:]][0]
                desired = pd.Series(fn(sdf), index=sdf.index).fillna(0.0).to_numpy(float)
                note(col, np.ascontiguousarray(desired.astype(np.int64).astype(float)).view("<u8"))
            else:
                note(col, as_bits(pandas_series(col, sdf, cache)))
    return symbol, {k: tuple(v) for k, v in counts.items()}


def check_signals(args) -> int:
    engine = find_engine(args.engine)
    _load_frames(args.data)
    symbols = sorted(_FRAMES)
    passes = [("perday", 1, "all"), ("perday", 1, "sweep"), ("perday", 5, "all"),
              ("continuous", 1, "all"), ("continuous", 15, "all"), ("continuous", 60, "sweep")]
    if args.signal_pass:
        passes = [(m, int(tf), ss) for m, tf, ss in (x.split(":") for x in args.signal_pass)]
    try:
        ctx = mp.get_context("fork")
    except ValueError:
        ctx = mp.get_context()
    failed = 0
    grand = 0
    for mode, tf, strategy_set in passes:
        with tempfile.TemporaryDirectory(prefix="replay-dump-") as tmp:
            subprocess.run(engine + ["dump", "--data", args.data, "--out", tmp, "--mode", mode,
                                     "--timeframe", str(tf), "--strategy-set", strategy_set], check=True)
            with open(os.path.join(tmp, "index.json")) as f:
                index = json.load(f)
            totals: dict[str, list[int]] = {}
            with ctx.Pool(min(args.jobs, len(symbols))) as pool:
                for _symbol, counts in pool.imap_unordered(
                        _signal_task, [(s, args.data, tmp, index) for s in symbols]):
                    for k, (bad, n) in counts.items():
                        t = totals.setdefault(k, [0, 0])
                        t[0] += bad
                        t[1] += n
        values = sum(n for _, n in totals.values())
        bad = {k: v for k, v in totals.items() if v[0]}
        indicators = sum(1 for k in totals if not k.startswith(("signal:", "<")))
        signals = sum(1 for k in totals if k.startswith("signal:"))
        grand += values
        failed += len(bad)
        print(f"{mode:<11}{tf:>3}-minute  {strategy_set:<6} {indicators:>3} candle and indicator series, "
              f"{signals:>3} strategies, {values:>13,} values: "
              f"{'all bit-identical' if not bad else 'MISMATCH'}")
        for k, (b, n) in sorted(bad.items()):
            print(f"    {k}: {b:,} of {n:,} differ")
    print()
    print(f"SIGNALS   {grand:,} values compared: " + ("0 differ" if not failed else f"{failed} series differ"))
    return 1 if failed else 0


def main() -> int:
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--data", default=os.path.join(HERE, "data_1min_long"))
    p.add_argument("--matrix", default=os.path.join(HERE, "parity_matrix.json"))
    p.add_argument("--golden", default=os.path.join(HERE, "parity_golden.json"))
    p.add_argument("--engine", default=None, help="path to replay.dll (default: the Release build)")
    p.add_argument("--config", action="append", help="check only this configuration (repeatable)")
    p.add_argument("--jobs", type=int, default=os.cpu_count() or 1)
    p.add_argument("--level", choices=["trades", "signals"], default="trades")
    p.add_argument("--signal-pass", action="append", metavar="MODE:MINUTES:SET",
                   help="with --level signals: compare only this pass, e.g. perday:5:all (repeatable)")
    p.add_argument("--write-golden", action="store_true")
    args = p.parse_args()
    if args.write_golden and args.config:
        sys.exit("--write-golden records every configuration; do not combine it with --config")
    return check_signals(args) if args.level == "signals" else check_trades(args)


if __name__ == "__main__":
    sys.exit(main())
