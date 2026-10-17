#!/usr/bin/env python3
"""
Four documented 1-min scalping strategies, tested honestly on 50 names, 1yr SIP data.
Multiple trades/session (real scalping), 1-min exits, market entry+stop pay SLIP_BPS,
target treated as a limit (0 cost). Out-of-sample: older 60% train / newer 40% test.
"""
import numpy as np, pandas as pd
from stock_backtest import load, FLAT_MIN, SLIP_BPS

def ema(a, span):
    al = 2.0 / (span + 1); out = np.empty_like(a, float); out[0] = a[0]
    for i in range(1, len(a)): out[i] = al * a[i] + (1 - al) * out[i-1]
    return out

def add_features(s):
    c, h, l, vw, v = s["c"], s["h"], s["l"], s["vw"], s["v"]
    s["vwap"] = np.cumsum(vw * v) / np.maximum(np.cumsum(v), 1)
    s["ema9"], s["ema21"] = ema(c, 9), ema(c, 21)
    macd = ema(c, 12) - ema(c, 26)
    s["hist"] = macd - ema(macd, 9)
    cs = pd.Series(c)
    s["bbm"] = cs.rolling(20).mean().to_numpy()
    sd = cs.rolling(20).std(ddof=0).to_numpy()
    s["bbu"], s["bbl"] = s["bbm"] + 2*sd, s["bbm"] - 2*sd
    # swing low/high over last 5 bars (for stops)
    s["swlo"] = pd.Series(l).rolling(5).min().to_numpy()
    s["swhi"] = pd.Series(h).rolling(5).max().to_numpy()
    return s

# exit scan returns (exit_px, via, exit_index) so the engine can resume after it
def exit_scan(s, i0, d, stop, target):
    h, l, c, mn = s["h"], s["l"], s["c"], s["mn"]
    for i in range(i0, len(c)):
        if mn[i] >= FLAT_MIN: return c[i], "eod", i
        if d == 1:
            if l[i] <= stop: return stop, "stop", i
            if target is not None and h[i] >= target: return target, "target", i
        else:
            if h[i] >= stop: return stop, "stop", i
            if target is not None and l[i] <= target: return target, "target", i
    return c[-1], "eod", len(c)-1

# ---------- signal generators: (s, i, **kw) -> None | (dir, stop, target) ----------
def sig_vwap_macd(s, i, Rmult):
    if s["mn"][i] < 35 or i < 1: return None
    c, vwap, hist, swlo, swhi = s["c"], s["vwap"], s["hist"], s["swlo"], s["swhi"]
    if c[i] > vwap[i] and hist[i-1] < 0 <= hist[i]:
        stop = swlo[i];  return (1, stop, c[i] + Rmult*(c[i]-stop)) if stop < c[i] else None
    if c[i] < vwap[i] and hist[i-1] > 0 >= hist[i]:
        stop = swhi[i];  return (-1, stop, c[i] - Rmult*(stop-c[i])) if stop > c[i] else None
    return None

def sig_ema_pullback(s, i, Rmult, marg_bps=5):
    if s["mn"][i] < 21 or i < 1: return None
    c, l, h, e9, e21 = s["c"], s["l"], s["h"], s["ema9"], s["ema21"]
    up = (e9[i]-e21[i])/c[i]*1e4 > marg_bps
    dn = (e21[i]-e9[i])/c[i]*1e4 > marg_bps
    if up and l[i] <= e9[i] < c[i]:
        stop = min(l[i], l[i-1]); return (1, stop, c[i]+Rmult*(c[i]-stop)) if stop < c[i] else None
    if dn and h[i] >= e9[i] > c[i]:
        stop = max(h[i], h[i-1]); return (-1, stop, c[i]-Rmult*(stop-c[i])) if stop > c[i] else None
    return None

def sig_bb_revert(s, i, _=None):
    if s["mn"][i] < 21 or i < 1: return None
    c, l, h, bbl, bbu, bbm = s["c"], s["l"], s["h"], s["bbl"], s["bbu"], s["bbm"]
    if np.isnan(bbm[i]): return None
    if c[i-1] < bbl[i-1] and c[i] > bbl[i]:      # pierced below then closed back in
        stop = min(l[i], l[i-1]); return (1, stop, bbm[i]) if stop < c[i] else None
    if c[i-1] > bbu[i-1] and c[i] < bbu[i]:
        stop = max(h[i], h[i-1]); return (-1, stop, bbm[i]) if stop > c[i] else None
    return None

def sig_orb_retest(s, i, or_min, Rmult):
    mn, c, l, h = s["mn"], s["c"], s["l"], s["h"]
    if mn[i] < or_min + 1: return None
    in_or = mn < or_min
    if in_or.sum() < or_min*0.6: return None
    hi, lo = h[in_or].max(), l[in_or].min()
    # require a prior break, then a retest hold on bar i
    broke_up = np.any(c[(mn >= or_min) & (mn < mn[i])] > hi)
    broke_dn = np.any(c[(mn >= or_min) & (mn < mn[i])] < lo)
    if broke_up and l[i] <= hi <= c[i]:
        stop = min(l[i], l[i-1]); return (1, stop, c[i]+Rmult*(c[i]-stop)) if stop < c[i] else None
    if broke_dn and h[i] >= lo >= c[i]:
        stop = max(h[i], h[i-1]); return (-1, stop, c[i]-Rmult*(stop-c[i])) if stop > c[i] else None
    return None

# ---------- multi-trade session engine ----------
def run_session(s, sig_fn, **kw):
    c, mn = s["c"], s["mn"]; out = []
    i = 1
    while i < len(c):
        if mn[i] >= FLAT_MIN: break
        sig = sig_fn(s, i, **kw)
        if sig:
            d, stop, target = sig
            entry = c[i]
            px, via, ei = exit_scan(s, i+1, d, stop, target)
            cost = SLIP_BPS + (0.0 if via == "target" else SLIP_BPS)
            out.append(d * (px - entry) / entry * 1e4 - cost)
            i = ei + 1
        else:
            i += 1
    return out

def run_split(days, sig_fn, **kw):
    tr, te = [], []; persym = {}
    for sym, sessions in days.items():
        cut = int(len(sessions) * 0.6)
        for k, s in enumerate(sessions):
            rs = run_session(s, sig_fn, **kw)
            if not rs: continue
            if k >= cut: te += rs; persym[sym] = persym.get(sym, 0) + sum(rs)
            else: tr += rs
    def st(a):
        a = np.array(a)
        if len(a) == 0: return dict(n=0, win=0, per=0, net=0)
        return dict(n=len(a), win=100*(a > 0).mean(), per=a.mean(), net=a.sum())
    prof = sum(1 for v in persym.values() if v > 0)
    return st(tr), st(te), prof, len(persym)

CONFIGS = [
    ("VWAP+MACD R1.5", sig_vwap_macd, dict(Rmult=1.5)),
    ("VWAP+MACD R2.0", sig_vwap_macd, dict(Rmult=2.0)),
    ("EMA9/21 pull R1.5", sig_ema_pullback, dict(Rmult=1.5)),
    ("EMA9/21 pull R2.0", sig_ema_pullback, dict(Rmult=2.0)),
    ("BB revert->mid", sig_bb_revert, dict()),
    ("ORB retest or5 R2", sig_orb_retest, dict(or_min=5, Rmult=2.0)),
    ("ORB retest or15 R2", sig_orb_retest, dict(or_min=15, Rmult=2.0)),
]

if __name__ == "__main__":
    print("loading + building features..."); days = load()
    for sessions in days.values():
        for s in sessions: add_features(s)
    print(f"{sum(len(v) for v in days.values())} session-days, cost={2*SLIP_BPS:.0f}bps rt (target exit=1 side)\n")
    print(f"{'strategy':20} | {'TRAIN (60%)':>22} | {'TEST (40%, unseen)':>30}")
    print(f"{'':20} | {'n':>6} {'win':>4} {'per':>6} | {'n':>6} {'win':>4} {'per':>6} {'net':>8} robust")
    print("-"*82)
    for name, fn, kw in CONFIGS:
        a, b, prof, tot = run_split(days, fn, **kw)
        if b["n"] == 0: print(f"{name:20} | few/no trades"); continue
        print(f"{name:20} | {a['n']:6d} {a['win']:4.0f} {a['per']:+6.1f} "
              f"| {b['n']:6d} {b['win']:4.0f} {b['per']:+6.1f} {b['net']:+8.0f} {prof}/{tot}")
