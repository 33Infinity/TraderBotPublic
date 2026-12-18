#!/usr/bin/env python3
"""
Does order-flow imbalance (OFI) predict forward returns? GROSS (no cost yet) — signal first.
Reads 30s order-flow buckets, builds OFI over several windows, correlates with forward
returns over several horizons (IC matrix), out-of-sample. Session-anchored (no cross-day).
"""
import glob, os
import numpy as np
import pandas as pd

DATA = os.path.join(os.path.dirname(os.path.abspath(__file__)), "data_ofi")
WINDOWS = [1, 4, 10, 20]     # OFI lookback in 30s buckets: 30s, 2m, 5m, 10m
HORIZONS = [2, 4, 10, 20]    # forward return horizon: 1m, 2m, 5m, 10m

def load_symbol(path):
    df = pd.read_csv(path)
    df["dt"] = pd.to_datetime(df["bucket_et"]); df["date"] = df["dt"].dt.date
    frames = []
    for d, g in df.groupby("date"):
        g = g.set_index("dt").sort_index()
        grid = pd.date_range(f"{d} 09:30:00", f"{d} 15:59:30", freq="30s")
        g = g.reindex(grid)
        g["close"] = g["close"].ffill()
        g[["buy_vol", "sell_vol", "ntrades"]] = g[["buy_vol", "sell_vol", "ntrades"]].fillna(0)
        g = g.dropna(subset=["close"])
        if len(g) < 100: continue
        g["signed"] = g["buy_vol"] - g["sell_vol"]
        g["tot"] = g["buy_vol"] + g["sell_vol"]
        g["date"] = d
        frames.append(g)
    return pd.concat(frames) if frames else None

def build(df):
    for w in WINDOWS:
        s = df.groupby("date")["signed"].rolling(w).sum().reset_index(level=0, drop=True)
        t = df.groupby("date")["tot"].rolling(w).sum().reset_index(level=0, drop=True)
        df[f"ofi{w}"] = s / t.replace(0, np.nan)
    for k in HORIZONS:
        fwd = df.groupby("date")["close"].shift(-k) / df["close"] - 1.0
        df[f"fwd{k}"] = fwd * 1e4   # bps
    return df

def ic_matrix(df, label):
    print(f"\n  IC (corr of OFI vs forward return) — {label}:")
    print("           " + "".join(f"fwd{k*30}s".rjust(9) for k in HORIZONS))
    for w in WINDOWS:
        row = f"  ofi {w*30:3d}s "
        for k in HORIZONS:
            sub = df[[f"ofi{w}", f"fwd{k}"]].dropna()
            ic = sub[f"ofi{w}"].corr(sub[f"fwd{k}"]) if len(sub) > 50 else np.nan
            row += f"{ic:+9.3f}"
        print(row)

def quintile(df, w, k, label):
    sub = df[[f"ofi{w}", f"fwd{k}"]].dropna().copy()
    sub["q"] = pd.qcut(sub[f"ofi{w}"], 5, labels=False, duplicates="drop")
    m = sub.groupby("q")[f"fwd{k}"].mean()
    print(f"\n  Fwd-{k*30}s return (bps) by OFI-{w*30}s quintile — {label}:")
    print("   " + "  ".join(f"Q{int(q)}:{v:+.2f}" for q, v in m.items()))

if __name__ == "__main__":
    parts = []
    for f in sorted(glob.glob(os.path.join(DATA, "ofi_*.csv"))):
        sym = os.path.basename(f)[4:-4]
        d = load_symbol(f)
        if d is None: continue
        d = build(d); d["sym"] = sym
        parts.append(d)
        print(f"{sym}: {len(d):,} buckets, {d['date'].nunique()} days")
    alld = pd.concat(parts)
    # OOS split by date
    dates = sorted(alld["date"].unique())
    cut = dates[int(len(dates)*0.6)]
    tr, te = alld[alld["date"] < cut], alld[alld["date"] >= cut]
    print(f"\nPooled {len(alld):,} buckets | train<{cut} ({len(tr):,}) | test>={cut} ({len(te):,})")
    ic_matrix(tr, "TRAIN")
    ic_matrix(te, "TEST (out-of-sample)")
    # spotlight the longest window / mid horizon (least bounce-contaminated)
    quintile(te, 10, 10, "TEST")
    quintile(te, 20, 20, "TEST")
