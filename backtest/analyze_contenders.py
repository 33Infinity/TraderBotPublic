#!/usr/bin/env python3
"""Head-to-head of the final 60-min contenders: return, win rate, drawdown,
per-day distribution, losing streaks, per-pair — so you can pick the ONE that
fits how you want to trade. Runs on data_oanda (native 60-min), weekends flat."""
import numpy as np
import pandas as pd
import backtest as bt
import sweep as sw

cfg0 = bt.Config(csv="data_oanda", out="output", day=None, units=10000,
                 stop_pips=None, target_pips=None)
df = bt.load(cfg0)
sessions = sorted(df["session"].unique())

CONTENDERS = [
    ("bbbreak_20_2.5   [breakout, max return]", sw.bb_break(20, 2.5), "trail_tight"),
    ("conf_donchian_vol[breakout, balanced]",  bt.CONFLUENCE_STRATEGIES["conf_donchian_vol"][0], "trail_tight"),
    ("rsirev_7_20_80   [reversion, hi win]",    sw.rsi_rev(7, 20, 80), "target_rr"),
    ("tfrev_ma100      [your MA+RSI+BB combo]", sw.trend_filtered_reversion(100, 14, 20, 2.0, 40, 60), "target_rr"),
]


def max_drawdown(cum):
    peak = np.maximum.accumulate(cum)
    return float((cum - peak).min()) if len(cum) else 0.0


def longest_losing_streak(pips):
    mx = cur = 0
    for p in pips:
        cur = cur + 1 if p < 0 else 0
        mx = max(mx, cur)
    return mx


for name, fn, prof in CONTENDERS:
    t = sw.run_combo(df, sessions, fn, sw.PROFILES[prof], tf=1, cont=True, flat_gap=6.0)
    if t.empty:
        print(name, "-> no trades\n"); continue
    t = t.sort_values("exit_time").reset_index(drop=True)
    cum = t["pips"].cumsum().to_numpy()
    dd = max_drawdown(cum)
    day = t.groupby("session")["pips"].sum()
    total = t["pips"].sum()
    print(name)
    print(f"  trades={len(t)}  win={100*(t.pips>0).mean():.0f}%  total={total:+.0f} pips")
    print(f"  max drawdown={dd:.0f} pips   return/drawdown={total/abs(dd):.1f}" if dd else "  no drawdown")
    print(f"  trading days={len(day)}  profitable={100*(day>0).mean():.0f}%  best day={day.max():+.0f}  worst day={day.min():+.0f}")
    print(f"  longest losing streak={longest_losing_streak(t.pips.to_numpy())} trades   "
          f"avg win={t.loc[t.pips>0,'pips'].mean():+.1f}  avg loss={t.loc[t.pips<0,'pips'].mean():+.1f}")
    pp = {s: round(g) for s, g in t.groupby("symbol")["pips"].sum().sort_values(ascending=False).items()}
    print(f"  per-pair pips: {pp}")
    print()
