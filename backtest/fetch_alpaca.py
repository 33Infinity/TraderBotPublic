#!/usr/bin/env python3
"""
Fetch 1-minute stock bars from Alpaca (paper/free IEX feed) into per-symbol CSVs.

Keys come from ALPACA_API_KEY / ALPACA_API_SECRET, or else from files on disk
(never pasted in chat / never printed):
  $ALPACA_KEY_DIR/apikey.txt and $ALPACA_KEY_DIR/apisecret.txt  (default ~/.alpaca)

Usage:
  python fetch_alpaca.py --test                 # quick SPY connectivity check
  python fetch_alpaca.py --days 365 --out data_stocks
"""
from __future__ import annotations
import argparse, csv, os, sys, time
from datetime import datetime, timedelta, timezone
from zoneinfo import ZoneInfo
import requests

ET = ZoneInfo("America/New_York")

KEY_DIR = os.environ.get("ALPACA_KEY_DIR", os.path.expanduser("~/.alpaca"))
DATA_URL = "https://data.alpaca.markets/v2/stocks/{sym}/bars"

UNIVERSE = [
    "SPY","QQQ","IWM","DIA","XLF","XLE","XLK","SMH",
    "AAPL","MSFT","NVDA","AMZN","GOOGL","META","TSLA","AMD","AVGO","NFLX","ORCL","CRM",
    "INTC","MU","QCOM","CSCO","AMAT","TXN",
    "JPM","BAC","WFC","GS","V","MA",
    "WMT","HD","COST","NKE","MCD","KO","PEP","DIS",
    "UNH","JNJ","PFE","XOM","CVX",
    "CAT","BA","GE","UBER","F",
]

def creds():
    k, s = os.environ.get("ALPACA_API_KEY", ""), os.environ.get("ALPACA_API_SECRET", "")
    if k and s:
        return k, s
    with open(os.path.join(KEY_DIR, "apikey.txt")) as f: k = f.read().strip()
    with open(os.path.join(KEY_DIR, "apisecret.txt")) as f: s = f.read().strip()
    if not k or not s:
        sys.exit("Empty Alpaca key/secret file.")
    return k, s

def session():
    k, s = creds()
    sess = requests.Session()
    sess.headers.update({"APCA-API-KEY-ID": k, "APCA-API-SECRET-KEY": s})
    return sess

def fetch_symbol(sess, sym, start, end, feed):
    out, token = [], None
    while True:
        params = {"timeframe": "1Min", "start": start, "end": end,
                  "limit": 10000, "adjustment": "all", "feed": feed}
        if token: params["page_token"] = token
        r = sess.get(DATA_URL.format(sym=sym), params=params, timeout=60)
        if r.status_code != 200:
            print(f"  {sym}: HTTP {r.status_code} {r.text[:160]}")
            return out, False
        j = r.json()
        for b in (j.get("bars") or []):
            out.append(b)  # keys: t,o,h,l,c,v,n,vw
        token = j.get("next_page_token")
        if not token: break
        time.sleep(0.12)
    return out, True

def write_csv(sym, bars, outdir, rth=True):
    path = os.path.join(outdir, f"bars_{sym}.csv")
    kept = 0
    with open(path, "w", newline="", encoding="utf-8") as f:
        w = csv.writer(f)
        w.writerow(["symbol","dt_et","open","high","low","close","volume","trades","vwap"])
        for b in bars:
            t = datetime.strptime(b["t"][:19], "%Y-%m-%dT%H:%M:%S").replace(tzinfo=timezone.utc).astimezone(ET)
            if rth and not ("09:30" <= t.strftime("%H:%M") < "16:00"):
                continue
            w.writerow([sym, t.strftime("%Y-%m-%d %H:%M:%S"), b["o"], b["h"], b["l"], b["c"],
                        b["v"], b.get("n",0), b.get("vw",0)])
            kept += 1
    return path, kept

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--days", type=int, default=365)
    ap.add_argument("--feed", default="sip")
    ap.add_argument("--out", default=os.path.join(os.path.dirname(__file__), "data_stocks"))
    ap.add_argument("--test", action="store_true")
    ap.add_argument("--symbols", default="")
    args = ap.parse_args()

    end = datetime.now(timezone.utc) - timedelta(minutes=20)  # free feed: avoid last ~15 min
    start = end - timedelta(days=args.days)
    s_iso = start.strftime("%Y-%m-%dT%H:%M:%SZ")
    e_iso = end.strftime("%Y-%m-%dT%H:%M:%SZ")
    sess = session()

    if args.test:
        bars, ok = fetch_symbol(sess, "SPY",
                                (end - timedelta(days=5)).strftime("%Y-%m-%dT%H:%M:%SZ"), e_iso, args.feed)
        print(f"SPY test: ok={ok} bars={len(bars)}")
        if bars:
            print("first:", bars[0]); print("last: ", bars[-1])
        return

    syms = [x.strip().upper() for x in args.symbols.split(",") if x.strip()] or UNIVERSE
    os.makedirs(args.out, exist_ok=True)
    print(f"Fetching {len(syms)} symbols, 1Min, {args.feed}, {s_iso}..{e_iso}")
    total = 0
    for i, sym in enumerate(syms, 1):
        bars, ok = fetch_symbol(sess, sym, s_iso, e_iso, args.feed)
        if ok:
            _, kept = write_csv(sym, bars, args.out)
            total += kept
            print(f"[{i}/{len(syms)}] {sym}: {kept} RTH bars (of {len(bars)} raw)")
        time.sleep(0.1)
    print(f"Done: {total:,} total bars into {args.out}")

if __name__ == "__main__":
    main()
