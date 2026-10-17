#!/usr/bin/env python3
"""
Limit-order vs market-order intraday test, with honest fill modeling + out-of-sample split.

Honesty guards:
  * A limit fills ONLY if price trades THROUGH it (bar low<=L for a buy); fill rate reported.
  * Cost: market side = SLIP_BPS; passive limit fill = 0; a stop is always a market exit (pays).
  * Out-of-sample: older 60% of each symbol's sessions = TRAIN, newer 40% = TEST.
  * Caveat: 1-min OHLC has no quotes/queue, so limit fills are approximate/directional.

Key hypothesis under test: limits capture spread for MEAN-REVERSION (aligned selection)
but suffer ADVERSE selection for BREAKOUT (you only fill the failed breakouts).
"""
import numpy as np
from stock_backtest import load, FLAT_MIN, SLIP_BPS

# ---- exit scan on 1-min bars; returns (exit_px, via in {'target','stop','eod'}) ----
def exit_scan(s, i0, d, stop, target):
    h, l, c, mn = s["h"], s["l"], s["c"], s["mn"]
    for i in range(i0, len(c)):
        if mn[i] >= FLAT_MIN:
            return c[i], "eod"
        if d == 1:
            if stop is not None and l[i] <= stop:   return stop, "stop"
            if target is not None and h[i] >= target: return target, "target"
        else:
            if stop is not None and h[i] >= stop:   return stop, "stop"
            if target is not None and l[i] <= target: return target, "target"
    return c[-1], "eod"

def ret_market(d, entry, exit_px):        # both sides cross the spread
    return d * (exit_px - entry) / entry * 1e4 - 2 * SLIP_BPS

def ret_limit(d, entry, exit_px, via):    # passive entry (0), stop/eod exit pays, target exit passive
    cost = 0.0 + (0.0 if via == "target" else SLIP_BPS)
    return d * (exit_px - entry) / entry * 1e4 - cost

# ============================ strategies ============================
# Each returns None (no signal) or (filled: bool, ret_bps or None).

def orb_market(s, or_min, target_R):
    mn, h, l, c = s["mn"], s["h"], s["l"], s["c"]
    in_or = mn < or_min
    if in_or.sum() < or_min * 0.6: return None
    hi, lo = h[in_or].max(), l[in_or].min()
    for i in np.where(mn >= or_min)[0]:
        if c[i] > hi:
            tgt = c[i] + target_R * (c[i]-lo) if target_R else None
            px, via = exit_scan(s, i+1, 1, lo, tgt); return (True, ret_market(1, c[i], px))
        if c[i] < lo:
            tgt = c[i] - target_R * (hi-c[i]) if target_R else None
            px, via = exit_scan(s, i+1, -1, hi, tgt); return (True, ret_market(-1, c[i], px))
    return None

def orb_limit(s, or_min, target_R):
    """Passive breakout: on a break, rest a limit AT the OR level; fill only on a pullback."""
    mn, h, l, c = s["mn"], s["h"], s["l"], s["c"]
    in_or = mn < or_min
    if in_or.sum() < or_min * 0.6: return None
    hi, lo = h[in_or].max(), l[in_or].min()
    for i in np.where(mn >= or_min)[0]:
        if c[i] > hi:   # broke up -> buy limit at hi, fill only if price comes back down to hi
            entry = hi
            for j in range(i+1, len(c)):
                if mn[j] >= FLAT_MIN: return (False, None)     # never pulled back -> no fill (missed)
                if l[j] <= entry:
                    stop = lo; tgt = entry + target_R*(entry-lo) if target_R else None
                    px, via = exit_scan(s, j+1, 1, stop, tgt); return (True, ret_limit(1, entry, px, via))
            return (False, None)
        if c[i] < lo:
            entry = lo
            for j in range(i+1, len(c)):
                if mn[j] >= FLAT_MIN: return (False, None)
                if h[j] >= entry:
                    stop = hi; tgt = entry - target_R*(hi-entry) if target_R else None
                    px, via = exit_scan(s, j+1, -1, stop, tgt); return (True, ret_limit(-1, entry, px, via))
            return (False, None)
    return None

def _vwap(s):
    pv = np.cumsum(s["vw"] * s["v"]); vv = np.cumsum(s["v"]); return pv / np.maximum(vv, 1)

def vwap_market(s, dev_bps, stop_bps):
    c, mn = s["c"], s["mn"]; vwap = _vwap(s)
    for i in range(len(c)):
        if mn[i] < 30 or mn[i] >= FLAT_MIN: continue
        dev = (c[i]-vwap[i])/vwap[i]*1e4
        if dev > dev_bps:
            px, via = exit_scan(s, i+1, -1, c[i]*(1+stop_bps/1e4), vwap[i]); return (True, ret_market(-1, c[i], px))
        if dev < -dev_bps:
            px, via = exit_scan(s, i+1, 1, c[i]*(1-stop_bps/1e4), vwap[i]); return (True, ret_market(1, c[i], px))
    return None

def vwap_limit(s, dev_bps, stop_bps):
    """Reversion with a passive entry: rest a limit at the stretched price; exit at VWAP (limit)."""
    c, l, h, mn = s["c"], s["l"], s["h"], s["mn"]; vwap = _vwap(s)
    for i in range(len(c)):
        if mn[i] < 30 or mn[i] >= FLAT_MIN: continue
        dev = (c[i]-vwap[i])/vwap[i]*1e4
        if dev < -dev_bps:              # below vwap -> buy the dip, limit at c[i]
            entry = c[i]
            for j in range(i+1, len(c)):
                if mn[j] >= FLAT_MIN: return (False, None)
                if l[j] <= entry:
                    px, via = exit_scan(s, j+1, 1, entry*(1-stop_bps/1e4), vwap[j]); return (True, ret_limit(1, entry, px, via))
            return (False, None)
        if dev > dev_bps:               # above vwap -> sell the pop, limit at c[i]
            entry = c[i]
            for j in range(i+1, len(c)):
                if mn[j] >= FLAT_MIN: return (False, None)
                if h[j] >= entry:
                    px, via = exit_scan(s, j+1, -1, entry*(1+stop_bps/1e4), vwap[j]); return (True, ret_limit(-1, entry, px, via))
            return (False, None)
    return None

# ============================ OOS runner ============================
def run_split(days, fn, **kw):
    buckets = {"train": [], "test": []}
    sig = {"train": 0, "test": 0}; fill = {"train": 0, "test": 0}
    persym_test = {}
    for sym, sessions in days.items():
        cut = int(len(sessions) * 0.6)
        for k, s in enumerate(sessions):
            res = fn(s, **kw)
            if res is None: continue
            seg = "test" if k >= cut else "train"
            sig[seg] += 1
            filled, ret = res
            if filled:
                fill[seg] += 1; buckets[seg].append(ret)
                if seg == "test": persym_test[sym] = persym_test.get(sym, 0) + ret
    def stat(seg):
        a = np.array(buckets[seg])
        if len(a) == 0: return dict(n=0, fillr=0, win=0, per=0, net=0)
        return dict(n=len(a), fillr=100*fill[seg]/max(1, sig[seg]), win=100*(a > 0).mean(),
                    per=a.mean(), net=a.sum())
    prof = sum(1 for v in persym_test.values() if v > 0)
    return stat("train"), stat("test"), prof, len(persym_test)

CONFIGS = [
    ("ORB or=5 tgt=2  MKT", orb_market, dict(or_min=5, target_R=2)),
    ("ORB or=5 tgt=2  LMT", orb_limit,  dict(or_min=5, target_R=2)),
    ("ORB or=15 tgt=1 MKT", orb_market, dict(or_min=15, target_R=1)),
    ("ORB or=15 tgt=1 LMT", orb_limit,  dict(or_min=15, target_R=1)),
    ("VWAPrev 50 MKT",      vwap_market, dict(dev_bps=50, stop_bps=80)),
    ("VWAPrev 50 LMT",      vwap_limit,  dict(dev_bps=50, stop_bps=80)),
    ("VWAPrev 100 MKT",     vwap_market, dict(dev_bps=100, stop_bps=80)),
    ("VWAPrev 100 LMT",     vwap_limit,  dict(dev_bps=100, stop_bps=80)),
]

if __name__ == "__main__":
    print("loading..."); days = load()
    print(f"{sum(len(v) for v in days.values())} session-days\n")
    print(f"{'strategy':22} | {'TRAIN (older 60%)':>30} | {'TEST (newer 40%)':>36}")
    print(f"{'':22} | {'fill%':>5} {'n':>5} {'win':>4} {'per':>6} | {'fill%':>5} {'n':>5} {'win':>4} {'per':>6} {'net':>7} robust")
    print("-"*104)
    for name, fn, kw in CONFIGS:
        tr, te, prof, tot = run_split(days, fn, **kw)
        print(f"{name:22} | {tr['fillr']:5.0f} {tr['n']:5d} {tr['win']:4.0f} {tr['per']:+6.1f} "
              f"| {te['fillr']:5.0f} {te['n']:5d} {te['win']:4.0f} {te['per']:+6.1f} {te['net']:+7.0f} {prof}/{tot}")
