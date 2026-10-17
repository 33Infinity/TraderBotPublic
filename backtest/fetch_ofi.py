#!/usr/bin/env python3
"""
Stream historical TRADES from Alpaca and aggregate to a compact 30-second
order-flow feature per symbol (raw ticks are NEVER stored). Trade signing = tick rule
(uptick=buy, downtick=sell, equal=carry). Output per symbol:
  bucket_et, buy_vol, sell_vol, ntrades, close
"""
from __future__ import annotations
import argparse, csv, os, sys, time
from datetime import datetime, timedelta, timezone
from zoneinfo import ZoneInfo
sys.path.insert(0, os.path.dirname(__file__))
import fetch_alpaca as fa

ET = ZoneInfo("America/New_York")
BASE = "https://data.alpaca.markets/v2/stocks/{sym}/trades"
BUCKET = 30  # seconds

def parse(t):
    return datetime.strptime(t[:19], "%Y-%m-%dT%H:%M:%S").replace(tzinfo=timezone.utc)

def stream_symbol(sess, sym, start, end, feed):
    url = BASE.format(sym=sym)
    token = None; agg = {}; last_px = None; last_sign = 1; n = 0
    while True:
        p = {"start": start, "end": end, "limit": 10000, "feed": feed}
        if token: p["page_token"] = token
        r = sess.get(url, params=p, timeout=90)
        if r.status_code != 200:
            print(f"  {sym}: HTTP {r.status_code} {r.text[:160]}"); break
        j = r.json(); arr = j.get("trades") or []
        for tr in arr:
            px = tr["p"]; sz = tr["s"]
            if last_px is None: sign = last_sign
            elif px > last_px: sign = 1
            elif px < last_px: sign = -1
            else: sign = last_sign
            last_px = px; last_sign = sign
            key = int(parse(tr["t"]).timestamp()) // BUCKET
            b = agg.get(key)
            if b is None: agg[key] = [sz if sign > 0 else 0, sz if sign < 0 else 0, 1, px]
            else:
                b[0] += sz if sign > 0 else 0; b[1] += sz if sign < 0 else 0
                b[2] += 1; b[3] = px
        n += len(arr)
        token = j.get("next_page_token")
        if not token: break
        time.sleep(0.05)
    return agg, n

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--days", type=int, default=14)
    ap.add_argument("--feed", default="sip")
    ap.add_argument("--symbols", default="SPY,QQQ,AAPL,NVDA,TSLA")
    ap.add_argument("--out", default=os.path.join(os.path.dirname(__file__), "data_ofi"))
    args = ap.parse_args()

    end = datetime.now(timezone.utc) - timedelta(minutes=20)
    start = end - timedelta(days=args.days)
    s_iso, e_iso = start.strftime("%Y-%m-%dT%H:%M:%SZ"), end.strftime("%Y-%m-%dT%H:%M:%SZ")
    os.makedirs(args.out, exist_ok=True)
    sess = fa.session()
    syms = [x.strip().upper() for x in args.symbols.split(",") if x.strip()]
    print(f"Streaming trades -> 30s order flow | {syms} | {s_iso}..{e_iso}")
    for sym in syms:
        t0 = time.time()
        agg, n = stream_symbol(sess, sym, s_iso, e_iso, args.feed)
        rows = 0
        path = os.path.join(args.out, f"ofi_{sym}.csv")
        with open(path, "w", newline="", encoding="utf-8") as f:
            w = csv.writer(f); w.writerow(["bucket_et", "buy_vol", "sell_vol", "ntrades", "close"])
            for key in sorted(agg):
                et = datetime.fromtimestamp(key*BUCKET, tz=timezone.utc).astimezone(ET)
                if not ("09:30" <= et.strftime("%H:%M") < "16:00"):
                    continue
                bv, sv, nt, px = agg[key]
                w.writerow([et.strftime("%Y-%m-%d %H:%M:%S"), bv, sv, nt, px]); rows += 1
        print(f"  {sym}: {n:,} trades streamed -> {rows:,} RTH 30s-buckets ({time.time()-t0:.0f}s)")
    print("Done:", args.out)

if __name__ == "__main__":
    main()
