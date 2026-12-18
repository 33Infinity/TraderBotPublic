#!/usr/bin/env python3
"""
Same four scalping strategies, but SIGNALS on 5-minute bars (continuous indicators,
session VWAP), EXITS simulated on the 1-minute path, intraday-only, OOS split.
"""
import numpy as np, pandas as pd, glob, os, sys
from stock_backtest import SLIP_BPS

DATA = os.path.join(os.path.dirname(os.path.abspath(__file__)), "data_stocks")
OPEN = 9*60+30
FLAT = 15*60+55 - OPEN   # 385 min since open
TF = int(sys.argv[1]) if len(sys.argv) > 1 else 5   # signal timeframe in minutes

def ema(a, span):
    al = 2/(span+1); o = np.empty_like(a, float); o[0] = a[0]
    for i in range(1, len(a)): o[i] = al*a[i] + (1-al)*o[i-1]
    return o

def prep(path):
    df = pd.read_csv(path); df["dt"] = pd.to_datetime(df["dt_et"]); df = df.set_index("dt").sort_index()
    df["pv"] = df["vwap"]*df["volume"]; df["date"] = df.index.normalize()
    day1m = {}
    for d, g in df.groupby("date"):
        mn = (g.index.hour*60 + g.index.minute - OPEN).to_numpy()
        day1m[d] = (g["high"].to_numpy(), g["low"].to_numpy(), g["close"].to_numpy(), mn)
    five = df.resample(f"{TF}min", label="right", closed="left").agg(
        {"open":"first","high":"max","low":"min","close":"last","volume":"sum","pv":"sum"}).dropna(subset=["close"])
    five["date"] = five.index.normalize()
    five["endmin"] = five.index.hour*60 + five.index.minute - OPEN
    c = five["close"].to_numpy()
    macd = ema(c,12) - ema(c,26); hist = macd - ema(macd,9)
    bbm = five["close"].rolling(20).mean().to_numpy(); sd = five["close"].rolling(20).std(ddof=0).to_numpy()
    five["cpv"] = five.groupby("date")["pv"].cumsum(); five["cv"] = five.groupby("date")["volume"].cumsum()
    F = dict(h=five["high"].to_numpy(), l=five["low"].to_numpy(), c=c,
             e9=ema(c,9), e21=ema(c,21), hist=hist, bbm=bbm, bbu=bbm+2*sd, bbl=bbm-2*sd,
             swlo=five["low"].rolling(5).min().to_numpy(), swhi=five["high"].rolling(5).max().to_numpy(),
             vwap=(five["cpv"]/five["cv"].replace(0,np.nan)).to_numpy(),
             endmin=five["endmin"].to_numpy(), date=five["date"].to_numpy())
    orlv = {}
    for d, idx in pd.Series(range(len(five)), index=five["date"].values).groupby(level=0):
        ii = idx.to_numpy()
        orlv[d] = (F["h"][ii[0]], F["l"][ii[0]],
                   F["h"][ii[:3]].max(), F["l"][ii[:3]].min())
    return F, day1m, orlv

def exit_on_1m(day, start_min, d, stop, target):
    h, l, c, mn = day
    i0 = int(np.searchsorted(mn, start_min))
    for i in range(i0, len(c)):
        if mn[i] >= FLAT: return c[i], "eod", mn[i]
        if d == 1:
            if l[i] <= stop: return stop, "stop", mn[i]
            if target is not None and h[i] >= target: return target, "target", mn[i]
        else:
            if h[i] >= stop: return stop, "stop", mn[i]
            if target is not None and l[i] <= target: return target, "target", mn[i]
    return c[-1], "eod", mn[-1] if len(mn) else FLAT

# ---- signals (global index i into 5-min arrays) ----
def s_vwap_macd(F, i, orlv, d0, Rmult):
    c, vwap, hist, swlo, swhi = F["c"], F["vwap"], F["hist"], F["swlo"], F["swhi"]
    if np.isnan(vwap[i]): return None
    if c[i] > vwap[i] and hist[i-1] < 0 <= hist[i]:
        st = swlo[i]; return (1, st, c[i]+Rmult*(c[i]-st)) if st < c[i] else None
    if c[i] < vwap[i] and hist[i-1] > 0 >= hist[i]:
        st = swhi[i]; return (-1, st, c[i]-Rmult*(st-c[i])) if st > c[i] else None
    return None

def s_ema(F, i, orlv, d0, Rmult, marg=5):
    c, l, h, e9, e21 = F["c"], F["l"], F["h"], F["e9"], F["e21"]
    if (e9[i]-e21[i])/c[i]*1e4 > marg and l[i] <= e9[i] < c[i]:
        st = min(l[i], l[i-1]); return (1, st, c[i]+Rmult*(c[i]-st)) if st < c[i] else None
    if (e21[i]-e9[i])/c[i]*1e4 > marg and h[i] >= e9[i] > c[i]:
        st = max(h[i], h[i-1]); return (-1, st, c[i]-Rmult*(st-c[i])) if st > c[i] else None
    return None

def s_bb(F, i, orlv, d0):
    c, l, h, bbl, bbu, bbm = F["c"], F["l"], F["h"], F["bbl"], F["bbu"], F["bbm"]
    if np.isnan(bbm[i]): return None
    if c[i-1] < bbl[i-1] and c[i] > bbl[i]:
        st = min(l[i], l[i-1]); return (1, st, bbm[i]) if st < c[i] else None
    if c[i-1] > bbu[i-1] and c[i] < bbu[i]:
        st = max(h[i], h[i-1]); return (-1, st, bbm[i]) if st > c[i] else None
    return None

def s_orb(F, i, orlv, d0, use15, Rmult):
    c, l, h, em = F["c"], F["l"], F["h"], F["endmin"]
    lv = orlv.get(F["date"][i])
    if lv is None: return None
    hi, lo = (lv[2], lv[3]) if use15 else (lv[0], lv[1])
    minbar = 3*TF if use15 else TF
    if em[i] <= minbar: return None
    if l[i] <= hi <= c[i]:
        st = min(l[i], l[i-1]); return (1, st, c[i]+Rmult*(c[i]-st)) if st < c[i] else None
    if h[i] >= lo >= c[i]:
        st = max(h[i], h[i-1]); return (-1, st, c[i]-Rmult*(st-c[i])) if st > c[i] else None
    return None

def run_symbol(F, day1m, orlv, sig, **kw):
    trades = []; n = len(F["c"]); cur = None; blocked = -1
    dates = F["date"]; em = F["endmin"]
    for i in range(1, n):
        if dates[i] != cur: cur = dates[i]; blocked = -1
        if em[i] < 1 or em[i] >= FLAT or em[i] <= blocked: continue
        s = sig(F, i, orlv, None, **kw)
        if not s: continue
        d, stop, target = s
        day = day1m.get(cur)
        if day is None: continue
        px, via, xmin = exit_on_1m(day, em[i], d, stop, target)
        cost = SLIP_BPS + (0.0 if via == "target" else SLIP_BPS)
        trades.append((cur, d*(px-F["c"][i])/F["c"][i]*1e4 - cost))
        blocked = xmin
    return trades

CONFIGS = [
    ("VWAP+MACD R1.5", s_vwap_macd, dict(Rmult=1.5)),
    ("VWAP+MACD R2.0", s_vwap_macd, dict(Rmult=2.0)),
    ("EMA9/21 pull R1.5", s_ema, dict(Rmult=1.5)),
    ("EMA9/21 pull R2.0", s_ema, dict(Rmult=2.0)),
    ("BB revert->mid", s_bb, dict()),
    ("ORB retest 5m R2", s_orb, dict(use15=False, Rmult=2.0)),
    ("ORB retest 15m R2", s_orb, dict(use15=True, Rmult=2.0)),
]

if __name__ == "__main__":
    print("prepping 5-min features per symbol...")
    preps = {}
    for f in sorted(glob.glob(os.path.join(DATA, "bars_*.csv"))):
        sym = os.path.basename(f)[5:-4]
        preps[sym] = prep(f)
    print(f"{len(preps)} symbols | signal timeframe = {TF}-min\n")
    print(f"{'strategy':20} | {'TRAIN (60%)':>22} | {'TEST (40%, unseen)':>30}")
    print(f"{'':20} | {'n':>6} {'win':>4} {'per':>6} | {'n':>6} {'win':>4} {'per':>6} {'net':>8} robust")
    print("-"*82)
    for name, sig, kw in CONFIGS:
        tr, te, persym = [], [], {}
        for sym, (F, day1m, orlv) in preps.items():
            t = run_symbol(F, day1m, orlv, sig, **kw)
            if not t: continue
            dts = sorted(set(d for d, _ in t))
            cut = dts[int(len(dts)*0.6)] if len(dts) > 2 else dts[-1]
            for d, r in t:
                if d >= cut: te.append(r); persym[sym] = persym.get(sym, 0)+r
                else: tr.append(r)
        def st(a):
            a = np.array(a)
            return dict(n=len(a), win=100*(a>0).mean() if len(a) else 0,
                        per=a.mean() if len(a) else 0, net=a.sum() if len(a) else 0)
        a, b = st(tr), st(te); prof = sum(1 for v in persym.values() if v > 0)
        print(f"{name:20} | {a['n']:6d} {a['win']:4.0f} {a['per']:+6.1f} "
              f"| {b['n']:6d} {b['win']:4.0f} {b['per']:+6.1f} {b['net']:+8.0f} {prof}/{len(persym)}")
