#!/usr/bin/env python3
"""
Exhaustive parameter sweep on the 5-min data: many strategies x parameters x
exit rules, ranked with an OUT-OF-SAMPLE split so we don't fool ourselves.

The month is split into first-half / second-half by date. A combo is only
"robust" if it's profitable in BOTH halves — that filters out the combos that
only look good because we tried hundreds and one got lucky (data mining).

Run:
  cd C:/Projects/TraderBot/backtest
  python sweep.py --csv data_oanda
Writes output/sweep_results.csv (every combo) and prints the robust leaders.
"""
from __future__ import annotations
import argparse, itertools, os
import numpy as np
import pandas as pd
import backtest as bt


# ── parameterized signal builders (each returns a desired-state Series) ──────
def ma_cross(fast, slow, kind="ema"):
    f = bt.ema if kind == "ema" else bt.sma
    return lambda d: np.sign(f(d["Closing"], fast) - f(d["Closing"], slow)).fillna(0.0)


def rsi_rev(n, lo, hi):
    def fn(d):
        r = bt.rsi(d["Closing"], n).to_numpy()
        out = np.zeros(len(r)); pos = 0.0
        for i in range(len(r)):
            if pos == 0:
                if r[i] < lo: pos = 1.0
                elif r[i] > hi: pos = -1.0
            elif pos == 1 and r[i] >= 50: pos = 0.0
            elif pos == -1 and r[i] <= 50: pos = 0.0
            out[i] = pos
        return pd.Series(out, index=d.index)
    return fn


def rsi_trend(n):
    return lambda d: np.sign(bt.rsi(d["Closing"], n) - 50).fillna(0.0)


def bb_rev(n, k):
    def fn(d):
        mid = bt.sma(d["Closing"], n); sd = d["Closing"].rolling(n).std()
        c = d["Closing"].to_numpy(); m = mid.to_numpy(); u = (mid + k*sd).to_numpy(); lo = (mid - k*sd).to_numpy()
        out = np.zeros(len(c)); pos = 0.0
        for i in range(len(c)):
            if np.isnan(m[i]): out[i] = pos; continue
            if pos == 0:
                if c[i] < lo[i]: pos = 1.0
                elif c[i] > u[i]: pos = -1.0
            elif pos == 1 and c[i] >= m[i]: pos = 0.0
            elif pos == -1 and c[i] <= m[i]: pos = 0.0
            out[i] = pos
        return pd.Series(out, index=d.index)
    return fn


def bb_break(n, k):
    def fn(d):
        mid = bt.sma(d["Closing"], n); sd = d["Closing"].rolling(n).std()
        st = pd.Series(0.0, index=d.index)
        st[d["Closing"] > mid + k*sd] = 1.0
        st[d["Closing"] < mid - k*sd] = -1.0
        return st.where(~mid.isna(), 0.0)
    return fn


def stoch_rev(n, lo, hi):
    def fn(d):
        k = bt.stoch_k(d, n).to_numpy()
        out = np.zeros(len(k)); pos = 0.0
        for i in range(len(k)):
            if np.isnan(k[i]): out[i] = pos; continue
            if pos == 0:
                if k[i] < lo: pos = 1.0
                elif k[i] > hi: pos = -1.0
            elif pos == 1 and k[i] >= 50: pos = 0.0
            elif pos == -1 and k[i] <= 50: pos = 0.0
            out[i] = pos
        return pd.Series(out, index=d.index)
    return fn


def macd_cross(fast, slow, sig):
    def fn(d):
        line, s = bt.macd(d["Closing"], fast, slow, sig)
        return np.sign(line - s).fillna(0.0)
    return fn


def donchian(n):
    def fn(d):
        hh = d["High"].rolling(n).max().shift(1); ll = d["Low"].rolling(n).min().shift(1)
        st = pd.Series(0.0, index=d.index)
        st[d["Closing"] > hh] = 1.0; st[d["Closing"] < ll] = -1.0
        return st.where(~(hh.isna() | ll.isna()), 0.0)
    return fn


# ── candlestick patterns (as entry signals, held `hold` bars) ───────────────
def _hold(sig: pd.Series, bars: int) -> pd.Series:
    """Forward-fill a one-shot +1/-1 signal for `bars` bars (a defined holding
    window; the engine's stop/target/trail still exit earlier)."""
    out = np.zeros(len(sig)); s = sig.to_numpy(); left = 0; cur = 0.0
    for i in range(len(s)):
        if s[i] != 0:
            cur = s[i]; left = bars
        if left > 0:
            out[i] = cur; left -= 1
        else:
            cur = 0.0
    return pd.Series(out, index=sig.index)


def engulfing(hold=6, trend_filter=False):
    def fn(d):
        o, c = d["Opening"], d["Closing"]
        po, pc = o.shift(1), c.shift(1)
        bull = (c > o) & (pc < po) & (c >= po) & (o <= pc)
        bear = (c < o) & (pc > po) & (c <= po) & (o >= pc)
        sig = pd.Series(0.0, index=d.index)
        sig[bull] = 1.0; sig[bear] = -1.0
        if trend_filter:  # only take engulfing in the direction of the 50-EMA
            e = bt.ema(c, 50)
            sig[(sig > 0) & (c < e)] = 0.0
            sig[(sig < 0) & (c > e)] = 0.0
        return _hold(sig, hold)
    return fn


def pin_bar(hold=6):
    def fn(d):
        o, h, l, c = d["Opening"], d["High"], d["Low"], d["Closing"]
        rng = (h - l).replace(0, np.nan)
        body = (c - o).abs()
        upper = h - c.combine(o, max)
        lower = c.combine(o, min) - l
        bull = (lower > 2 * body) & (lower / rng > 0.5)     # long lower wick
        bear = (upper > 2 * body) & (upper / rng > 0.5)     # long upper wick
        sig = pd.Series(0.0, index=d.index)
        sig[bull] = 1.0; sig[bear] = -1.0
        return _hold(sig.fillna(0.0), hold)
    return fn


# ── EXPLICIT MA + RSI + Bollinger combinations (one strategy, several indicators) ──
def trend_filtered_reversion(ma_n, rsi_n, bb_n, bb_k, rsi_buy, rsi_sell):
    """MA sets the regime; RSI + Bollinger time the entry WITHIN it.
    Uptrend (close>MA): buy dips (RSI<buy AND close<lower band), exit at mid band.
    Downtrend (close<MA): sell rips (RSI>sell AND close>upper band), exit at mid."""
    def fn(d):
        c = d["Closing"]
        ma = bt.ema(c, ma_n).to_numpy()
        r = bt.rsi(c, rsi_n).to_numpy()
        mid = bt.sma(c, bb_n); sd = c.rolling(bb_n).std()
        lo = (mid - bb_k * sd).to_numpy(); up = (mid + bb_k * sd).to_numpy(); m = mid.to_numpy()
        cc = c.to_numpy(); out = np.zeros(len(cc)); pos = 0.0
        for i in range(len(cc)):
            if np.isnan(m[i]) or np.isnan(ma[i]):
                out[i] = pos; continue
            if pos == 0:
                if cc[i] > ma[i] and r[i] < rsi_buy and cc[i] < lo[i]:
                    pos = 1.0
                elif cc[i] < ma[i] and r[i] > rsi_sell and cc[i] > up[i]:
                    pos = -1.0
            elif pos == 1 and cc[i] >= m[i]:
                pos = 0.0
            elif pos == -1 and cc[i] <= m[i]:
                pos = 0.0
            out[i] = pos
        return pd.Series(out, index=d.index)
    return fn


def triple_agree_reversion(ma_n, rsi_n, bb_n, bb_k, rsi_lo, rsi_hi):
    """All three agree on the extreme: close beyond Bollinger AND RSI extreme AND
    price stretched from its MA. Fade back to the mean."""
    def fn(d):
        c = d["Closing"]
        ma = bt.ema(c, ma_n).to_numpy(); r = bt.rsi(c, rsi_n).to_numpy()
        mid = bt.sma(c, bb_n); sd = c.rolling(bb_n).std()
        lo = (mid - bb_k * sd).to_numpy(); up = (mid + bb_k * sd).to_numpy(); m = mid.to_numpy()
        cc = c.to_numpy(); out = np.zeros(len(cc)); pos = 0.0
        for i in range(len(cc)):
            if np.isnan(m[i]) or np.isnan(ma[i]):
                out[i] = pos; continue
            if pos == 0:
                if cc[i] < lo[i] and r[i] < rsi_lo and cc[i] < ma[i]:
                    pos = 1.0
                elif cc[i] > up[i] and r[i] > rsi_hi and cc[i] > ma[i]:
                    pos = -1.0
            elif pos == 1 and cc[i] >= m[i]:
                pos = 0.0
            elif pos == -1 and cc[i] <= m[i]:
                pos = 0.0
            out[i] = pos
        return pd.Series(out, index=d.index)
    return fn


def triple_agree_trend(ema_f, ema_s, rsi_n, bb_n):
    """Momentum confluence: MA cross up AND RSI>50 AND close above Bollinger mid."""
    def fn(d):
        c = d["Closing"]
        ef, es = bt.ema(c, ema_f), bt.ema(c, ema_s)
        r = bt.rsi(c, rsi_n); mid = bt.sma(c, bb_n)
        long = (ef > es) & (r > 50) & (c > mid)
        short = (ef < es) & (r < 50) & (c < mid)
        st = pd.Series(0.0, index=d.index)
        st[long.fillna(False)] = 1.0; st[short.fillna(False)] = -1.0
        return st
    return fn


def add_combined(S: dict):
    for ma in (50, 100):
        for rb, rs in ((40, 60), (35, 65)):
            S[f"tfrev_ma{ma}_rsi{rb}{rs}"] = trend_filtered_reversion(ma, 14, 20, 2.0, rb, rs)
    for rl, rh in ((30, 70), (25, 75)):
        S[f"triple_rev_{rl}{rh}"] = triple_agree_reversion(20, 14, 20, 2.0, rl, rh)
    for f, s in ((9, 21), (20, 50)):
        S[f"triple_trend_{f}{s}"] = triple_agree_trend(f, s, 14, 20)
    return S


def build_strategies() -> dict:
    S = {}
    for f, s in [(5, 13), (8, 21), (9, 21), (10, 30), (12, 26), (20, 50), (5, 20), (9, 50)]:
        S[f"ema_{f}_{s}"] = ma_cross(f, s, "ema")
    for f, s in [(10, 30), (20, 50), (50, 100)]:
        S[f"sma_{f}_{s}"] = ma_cross(f, s, "sma")
    for n in [7, 14, 21]:
        for lo, hi in [(20, 80), (25, 75), (30, 70), (35, 65)]:
            S[f"rsirev_{n}_{lo}_{hi}"] = rsi_rev(n, lo, hi)
    for n in [9, 14]:
        S[f"rsitrend_{n}"] = rsi_trend(n)
    for n, k in [(20, 2.0), (20, 2.5), (14, 2.0), (30, 2.0)]:
        S[f"bbrev_{n}_{k}"] = bb_rev(n, k)
        S[f"bbbreak_{n}_{k}"] = bb_break(n, k)
    for n, lo, hi in [(14, 20, 80), (14, 25, 75), (9, 20, 80)]:
        S[f"stochrev_{n}_{lo}_{hi}"] = stoch_rev(n, lo, hi)
    for fast, slow, sig in [(12, 26, 9), (8, 21, 5), (5, 13, 4)]:
        S[f"macd_{fast}_{slow}_{sig}"] = macd_cross(fast, slow, sig)
    for n in [20, 30, 50]:
        S[f"donch_{n}"] = donchian(n)
    for hold in [4, 8]:
        S[f"engulf_{hold}"] = engulfing(hold)
        S[f"engulf_trend_{hold}"] = engulfing(hold, trend_filter=True)
        S[f"pinbar_{hold}"] = pin_bar(hold)
    # plus the 15 hand-built confluence combos
    for name, (fn, _) in bt.CONFLUENCE_STRATEGIES.items():
        S[name] = fn
    add_combined(S)   # the explicit MA + RSI + Bollinger combinations
    return S


# ── exit-rule profiles ──────────────────────────────────────────────────────
PROFILES = {
    "trail_wide": dict(stop_pips=12, target_pips=None, trail_pips=10, min_hold=3, cooldown=1),
    "trail_tight": dict(stop_pips=8, target_pips=None, trail_pips=6, min_hold=2, cooldown=1),
    "target_rr":  dict(stop_pips=15, target_pips=10, trail_pips=None, min_hold=2, cooldown=1),
}


def run_combo(df, sessions, strat_fn, prof, tf=1, cont=False, flat_gap=None) -> pd.DataFrame:
    cfg = bt.Config(csv="", out="", day=None, units=10000, max_spread_pips=2.0,
                    flat_gap_hours=flat_gap, **prof)
    trades = []
    if cont:  # one continuous series per pair across the whole period
        for sym, sdf in df.groupby("Symbol"):
            sdf = sdf.sort_values("DateTimeOpen").reset_index(drop=True)
            if tf > 1:
                sdf = bt.resample_tf(sdf, tf)
            try:
                desired = pd.Series(strat_fn(sdf), index=sdf.index)
            except Exception:
                continue
            trades.extend(bt.run_strategy(sdf, sym, "x", desired, cfg, "period"))
        tdf = pd.DataFrame([t.__dict__ for t in trades])
        if not tdf.empty:
            tdf["session"] = pd.to_datetime(tdf["entry_time"]).dt.date.astype(str)
        return tdf
    for sess in sessions:  # per-day (intraday)
        day_df = df[df["session"] == sess]
        for sym, sdf in day_df.groupby("Symbol"):
            sdf = sdf.sort_values("DateTimeOpen").reset_index(drop=True)
            if tf > 1:
                sdf = bt.resample_tf(sdf, tf)
            try:
                desired = pd.Series(strat_fn(sdf), index=sdf.index)
            except Exception:
                continue
            trades.extend(bt.run_strategy(sdf, sym, "x", desired, cfg, sess))
    return pd.DataFrame([t.__dict__ for t in trades])


def metrics(tdf, half_cut):
    if tdf.empty:
        return None
    def daily(sub):
        g = sub.groupby("session")["pips"].sum()
        return g.sum(), (g > 0).mean() if len(g) else 0.0, g.mean() if len(g) else 0.0
    tot, pct_days, mean_day = daily(tdf)
    a = tdf[tdf["session"] < half_cut]; b = tdf[tdf["session"] >= half_cut]
    ta = a["pips"].sum() if not a.empty else 0.0
    tb = b["pips"].sum() if not b.empty else 0.0
    return dict(trades=len(tdf), total_pips=round(tot, 1),
               pct_days_profitable=round(pct_days, 3), mean_daily_pips=round(mean_day, 2),
               win_rate=round((tdf["pips"] > 0).mean(), 3),
               first_half_pips=round(ta, 1), second_half_pips=round(tb, 1),
               robust=(ta > 0 and tb > 0))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--csv", default="data_oanda")
    ap.add_argument("--out", default=os.path.join(os.path.dirname(__file__), "output"))
    ap.add_argument("--timeframe", type=int, default=1)
    ap.add_argument("--continuous", action="store_true")
    ap.add_argument("--flat-gap-hours", type=float, default=0.0,
                    help="flatten (don't hold) across gaps bigger than this many hours, e.g. 6 for weekends")
    args = ap.parse_args()

    cfg0 = bt.Config(csv=args.csv, out=args.out, day=None, units=10000, stop_pips=None, target_pips=None)
    df = bt.load(cfg0)
    sessions = sorted(df["session"].unique())
    half_cut = sessions[len(sessions) // 2]  # date that splits the month in two
    strategies = build_strategies()
    combos = list(itertools.product(strategies.items(), PROFILES.items()))
    print(f"{len(strategies)} strategies x {len(PROFILES)} exit profiles = {len(combos)} combos")
    print(f"out-of-sample split at {half_cut} (first half < it, second half >=)\n")

    _spacing = df.sort_values("DateTimeOpen").groupby("Symbol")["DateTimeOpen"].apply(lambda s: s.diff().median()).median()
    native_min = int(round(_spacing / pd.Timedelta(minutes=1)))
    eff_min = native_min * (args.timeframe if args.timeframe > 1 else 1)
    print(f"native bar ~{native_min}min  x resample {args.timeframe}  ->  effective {eff_min}min bars  "
          f"| continuous={args.continuous}  flat_gap={args.flat_gap_hours or None}\n")
    rows = []
    for i, ((sname, sfn), (pname, prof)) in enumerate(combos, 1):
        tdf = run_combo(df, sessions, sfn, prof, tf=args.timeframe,
                        cont=args.continuous, flat_gap=args.flat_gap_hours or None)
        m = metrics(tdf, half_cut)
        if m:
            rows.append({"strategy": sname, "exit": pname, **m})
        if i % 25 == 0:
            print(f"  ...{i}/{len(combos)}")

    res = pd.DataFrame(rows)
    os.makedirs(args.out, exist_ok=True)
    path = os.path.join(args.out, "sweep_results.csv")
    res.sort_values("total_pips", ascending=False).to_csv(path, index=False)

    robust = res[res["robust"]].sort_values("total_pips", ascending=False)
    print(f"\n=== ROBUST combos (profitable in BOTH halves) — {len(robust)} of {len(res)} ===")
    cols = ["strategy", "exit", "trades", "win_rate", "total_pips", "pct_days_profitable",
            "first_half_pips", "second_half_pips"]
    print(robust[cols].head(25).to_string(index=False) if not robust.empty
          else "  NONE — no combo was profitable in both halves of the month.")
    print(f"\nAll {len(res)} combos written to {path}")


if __name__ == "__main__":
    main()
