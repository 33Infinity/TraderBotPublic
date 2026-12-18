#!/usr/bin/env python3
"""
Intraday stock backtester — session-anchored, flat by the close, exits simulated
on the 1-MINUTE path (no bar-resolution mirage). Returns measured in basis points
of entry price so a $600 SPY and a $12 F are directly comparable.

Cost model: SLIP_BPS per side (spread/slippage) since Alpaca bars have no quote.
Robustness metric that matters: % of the 50 symbols that are net-profitable.
"""
import os, glob, re
import numpy as np
import pandas as pd

DATA = os.path.join(os.path.dirname(os.path.abspath(__file__)), "data_stocks")
SLIP_BPS = 1.0          # per side; round-trip cost = 2 * SLIP_BPS
FLAT_HHMM = "15:55"     # force-flat time (avoid the close auction)

# ---------- bar files: one per symbol and month ----------
def bar_files():
    """symbol -> its CSVs in time order. The data is stored one file per
    symbol and month (bars_<SYM>_<YYYY-MM>.csv); a single bars_<SYM>.csv,
    as fetch_alpaca.py writes it, works too."""
    files = {}
    for f in sorted(glob.glob(os.path.join(DATA, "bars_*.csv"))):
        m = re.fullmatch(r"bars_(.+?)(?:_\d{4}-\d{2})?\.csv", os.path.basename(f))
        if m:
            files.setdefault(m.group(1), []).append(f)
    return dict(sorted(files.items()))

def read_bars(paths):
    """One symbol's bars from all of its files, in file order."""
    return pd.concat([pd.read_csv(p) for p in paths], ignore_index=True)

# ---------- load: per-symbol -> list of day sessions as numpy arrays ----------
def load():
    days = {}
    for sym, paths in bar_files().items():
        df = read_bars(paths)
        if df.empty: continue
        df["dt"] = pd.to_datetime(df["dt_et"])
        df["date"] = df["dt"].dt.date
        df["min"] = df["dt"].dt.hour * 60 + df["dt"].dt.minute - (9*60+30)  # minutes since 9:30
        sessions = []
        for d, g in df.groupby("date"):
            g = g.sort_values("dt")
            if len(g) < 60:  # skip half-days / thin sessions
                continue
            sessions.append(dict(
                date=d,
                mn=g["min"].to_numpy(),
                o=g["open"].to_numpy(), h=g["high"].to_numpy(),
                l=g["low"].to_numpy(), c=g["close"].to_numpy(),
                v=g["volume"].to_numpy(), vw=g["vwap"].to_numpy(),
            ))
        days[sym] = sessions
    return days

FLAT_MIN = int(FLAT_HHMM[:2]) * 60 + int(FLAT_HHMM[3:]) - (9*60+30)

# ---------- generic 1-min exit simulator ----------
def exit_sim(s, start_i, direction, stop, target):
    """Walk 1-min bars from start_i; return (exit_price). Flat by FLAT_MIN."""
    h, l, c, mn = s["h"], s["l"], s["c"], s["mn"]
    n = len(c)
    for i in range(start_i, n):
        if mn[i] >= FLAT_MIN:
            return c[i]
        if direction == 1:
            if stop is not None and l[i] <= stop: return stop
            if target is not None and h[i] >= target: return target
        else:
            if stop is not None and h[i] >= stop: return stop
            if target is not None and l[i] <= target: return target
    return c[-1]

def bps(direction, entry, exit_px):
    return direction * (exit_px - entry) / entry * 1e4 - 2 * SLIP_BPS

# ---------- strategies: each yields at most one trade per session ----------
def orb(s, or_min, target_R, both):
    """Opening-range breakout: first break of the first `or_min` minutes' range."""
    mn, h, l, c = s["mn"], s["h"], s["l"], s["c"]
    in_or = mn < or_min
    if in_or.sum() < or_min * 0.6: return None
    hi, lo = h[in_or].max(), l[in_or].min()
    idx = np.where(mn >= or_min)[0]
    for i in idx:
        if c[i] > hi:
            entry, d, stop = c[i], 1, lo
            tgt = entry + target_R * (entry - stop) if target_R else None
            return bps(d, entry, exit_sim(s, i+1, d, stop, tgt))
        if both and c[i] < lo:
            entry, d, stop = c[i], -1, hi
            tgt = entry - target_R * (stop - entry) if target_R else None
            return bps(d, entry, exit_sim(s, i+1, d, stop, tgt))
    return None

def momentum(s, by_min, thr_bps, stop_bps):
    """If the session is up/down > thr by `by_min`, ride the move to the close."""
    mn, c, o = s["mn"], s["c"], s["o"]
    open_px = o[0]
    idx = np.where(mn >= by_min)[0]
    if len(idx) == 0: return None
    i = idx[0]
    ret = (c[i] - open_px) / open_px * 1e4
    if ret > thr_bps:
        d, stop = 1, c[i] * (1 - stop_bps/1e4)
    elif ret < -thr_bps:
        d, stop = -1, c[i] * (1 + stop_bps/1e4)
    else:
        return None
    return bps(d, c[i], exit_sim(s, i+1, d, stop, None))

def vwap_reversion(s, dev_bps, stop_bps):
    """Fade a stretch away from session VWAP; exit back at VWAP, stop, or EOD."""
    mn, c, h, l, vw, v = s["mn"], s["c"], s["h"], s["l"], s["vw"], s["v"]
    cum_pv = np.cumsum(vw * v); cum_v = np.cumsum(v)
    vwap = cum_pv / np.maximum(cum_v, 1)
    for i in range(len(c)):
        if mn[i] < 30 or mn[i] >= FLAT_MIN: continue
        dev = (c[i] - vwap[i]) / vwap[i] * 1e4
        if dev > dev_bps:      # stretched above -> short back to vwap
            d, entry, stop, tgt = -1, c[i], c[i]*(1+stop_bps/1e4), vwap[i]
            return bps(d, entry, exit_sim(s, i+1, d, stop, tgt))
        if dev < -dev_bps:     # stretched below -> long back to vwap
            d, entry, stop, tgt = 1, c[i], c[i]*(1-stop_bps/1e4), vwap[i]
            return bps(d, entry, exit_sim(s, i+1, d, stop, tgt))
    return None

# ---------- run a strategy across the whole universe ----------
def run(days, fn, **kw):
    per_sym = {}
    allr = []
    for sym, sessions in days.items():
        rs = [fn(s, **kw) for s in sessions]
        rs = [r for r in rs if r is not None]
        if rs:
            per_sym[sym] = float(np.sum(rs))
            allr += rs
    a = np.array(allr)
    if len(a) == 0: return None
    cum = np.cumsum(a); dd = float((cum - np.maximum.accumulate(cum)).min())
    prof = sum(1 for v in per_sym.values() if v > 0)
    return dict(n=len(a), win=100*(a > 0).mean(), net=a.sum(), per=a.mean(),
                dd=dd, sym_prof=prof, sym_tot=len(per_sym))

CONFIGS = []
for om in (5, 15, 30, 60):
    for tR in (None, 1, 2):
        CONFIGS.append((f"ORB or={om} tgt={tR}", orb, dict(or_min=om, target_R=tR, both=True)))
for by in (30, 60):
    for thr in (30, 75):
        CONFIGS.append((f"MOM by={by}m thr={thr}bps", momentum, dict(by_min=by, thr_bps=thr, stop_bps=100)))
for dv in (50, 100):
    CONFIGS.append((f"VWAPrev dev={dv}bps", vwap_reversion, dict(dev_bps=dv, stop_bps=80)))

if __name__ == "__main__":
    print("loading...")
    days = load()
    nsym = len(days); nsess = sum(len(v) for v in days.values())
    print(f"{nsym} symbols, {nsess} session-days, cost={2*SLIP_BPS:.0f}bps round-trip\n")
    print(f"{'strategy':22} | {'n':>5} {'win%':>5} {'net bps':>8} {'per':>6} {'DD':>7} | robustness")
    print("-"*80)
    rows = []
    for name, fn, kw in CONFIGS:
        r = run(days, fn, **kw)
        if not r:
            print(f"{name:22} | no trades"); continue
        rows.append((name, r))
        print(f"{name:22} | {r['n']:5d} {r['win']:5.0f} {r['net']:+8.0f} {r['per']:+6.1f} {r['dd']:7.0f} "
              f"| {r['sym_prof']}/{r['sym_tot']} symbols profitable")
    print("\nTop by net (per-trade bps AFTER cost, and symbol-robustness):")
    for name, r in sorted(rows, key=lambda x: -x[1]['net'])[:5]:
        print(f"  {name:22} net={r['net']:+.0f}bps  per={r['per']:+.1f}bps  win={r['win']:.0f}%  "
              f"robust={r['sym_prof']}/{r['sym_tot']}")
