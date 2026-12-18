#!/usr/bin/env python3
"""
Fetch ~1 month of 1-minute candles from OANDA's practice (demo) API and write
one CSV per UTC day, in the same column format the backtester reads.

SECURITY — your API token never goes in this file or in chat. Provide it via
EITHER:
  * an environment variable:   export OANDA_API_TOKEN=xxxxx  (Linux/macOS)
                               set OANDA_API_TOKEN=xxxxx     (Windows)
                               $env:OANDA_API_TOKEN="xxxxx"   (PowerShell)
  * or a file in your home dir: ~/.oanda_token  (just the token, one line)
The token is a demo/practice token — it can't touch real money — but treat it
like a password anyway.

Run:
  cd backtest
  python fetch_oanda.py                 # last 30 days, all 10 pairs
  python fetch_oanda.py --days 30 --out data_oanda

Then backtest against the folder:
  python backtest.py --csv data_oanda --strategy-set confluence --timeframe 5 ...
  python backtest.py --rank
"""
from __future__ import annotations

import argparse
import csv
import os
import sys
import time
from collections import defaultdict
from datetime import datetime, timedelta, timezone

import requests  # pip install requests  (almost always already present)

PRACTICE_HOST = "https://api-fxpractice.oanda.com"
INSTRUMENTS = [
    "AUD_USD", "EUR_JPY", "EUR_USD", "GBP_JPY", "GBP_USD",
    "NZD_USD", "USD_CAD", "USD_CHF", "USD_JPY", "USD_MXN",
]
MAX_COUNT = 5000  # OANDA per-request cap


def get_token() -> str:
    tok = os.environ.get("OANDA_API_TOKEN")
    if tok:
        return tok.strip()
    path = os.path.expanduser("~/.oanda_token")
    if os.path.exists(path):
        with open(path) as f:
            return f.read().strip()
    sys.exit(
        "No OANDA token found. Set OANDA_API_TOKEN, or put the token in "
        "~/.oanda_token (one line). Do NOT paste it into chat or commit it."
    )


def rfc3339(dt: datetime) -> str:
    return dt.astimezone(timezone.utc).strftime("%Y-%m-%dT%H:%M:%S.000000000Z")


def parse_time(s: str) -> datetime:
    """OANDA sends nanosecond RFC3339 (e.g. '...00.000000000Z') which Python 3.10's
    fromisoformat rejects. Candle times are on the minute, so parse the seconds part."""
    return datetime.strptime(s[:19], "%Y-%m-%dT%H:%M:%S").replace(tzinfo=timezone.utc)


def granularity_for(minutes: int) -> str:
    if minutes == 60:
        return "H1"
    if minutes in (1, 2, 4, 5, 10, 15, 30):
        return f"M{minutes}"
    raise SystemExit(f"Unsupported --minutes {minutes}; use 1,2,4,5,10,15,30 or 60.")


def fetch_instrument(sess: requests.Session, instrument: str, start: datetime,
                     end: datetime, minutes: int):
    """Walk forward from `start` in <=5000-candle pages until `end`."""
    url = f"{PRACTICE_HOST}/v3/instruments/{instrument}/candles"
    gran = granularity_for(minutes)
    step = timedelta(minutes=minutes)
    cursor = start
    out = []
    while cursor < end:
        params = {
            "granularity": gran,
            "price": "BA",              # bid + ask OHLC
            "from": rfc3339(cursor),
            "count": MAX_COUNT,
            "smooth": "false",
        }
        r = sess.get(url, params=params, timeout=30)
        if r.status_code != 200:
            print(f"  {instrument}: HTTP {r.status_code} — {r.text[:200]}")
            break
        candles = r.json().get("candles", [])
        if not candles:
            break
        last_time = None
        for c in candles:
            if not c.get("complete"):
                continue
            t = parse_time(c["time"])
            if t >= end:
                break
            b, a = c["bid"], c["ask"]
            mid = lambda k: (float(b[k]) + float(a[k])) / 2.0
            out.append({
                "Symbol": instrument,
                "DateTimeOpen": t.strftime("%Y-%m-%d %H:%M:%S.000"),
                "DateTimeClose": (t + step).strftime("%Y-%m-%d %H:%M:%S.000"),
                "Opening": f"{mid('o'):.6f}", "High": f"{mid('h'):.6f}",
                "Low": f"{mid('l'):.6f}", "Closing": f"{mid('c'):.6f}",
                "Volume": f"{float(c.get('volume', 0)):.6f}",
                "Bid": f"{float(b['c']):.6f}", "Ask": f"{float(a['c']):.6f}",
                "_date": t.date().isoformat(),
            })
            last_time = t
        if last_time is None or len(candles) < MAX_COUNT:
            # advance past the last returned candle even if none were complete
            cursor = parse_time(candles[-1]["time"]) + step
            if len(candles) < MAX_COUNT:
                break
        else:
            cursor = last_time + step
        time.sleep(0.15)  # be polite to the API
    return out


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--days", type=int, default=30)
    ap.add_argument("--minutes", type=int, default=5,
                    help="candle size in minutes (1,2,4,5,10,15,30 or 60). Default 5.")
    ap.add_argument("--out", default=os.path.join(os.path.dirname(__file__), "data_oanda"))
    args = ap.parse_args()

    token = get_token()
    end = datetime.now(timezone.utc)
    start = end - timedelta(days=args.days)
    os.makedirs(args.out, exist_ok=True)

    sess = requests.Session()
    sess.headers.update({"Authorization": f"Bearer {token}", "Accept-Datetime-Format": "RFC3339"})

    by_day: dict[str, list] = defaultdict(list)
    print(f"Granularity: {granularity_for(args.minutes)} ({args.minutes}-min)  |  last {args.days} days")
    for inst in INSTRUMENTS:
        print(f"Fetching {inst} ...")
        rows = fetch_instrument(sess, inst, start, end, args.minutes)
        print(f"  {len(rows)} candles")
        for row in rows:
            by_day[row.pop("_date")].append(row)

    cols = ["RowId", "DateTimeInsert", "Exchange", "Symbol", "DateTimeOpen", "DateTimeClose",
            "Opening", "Closing", "Low", "High", "Volume", "Bid", "Ask",
            "NumberOfTrades", "TakerBuyBaseAssetVolume"]
    now = end.strftime("%Y-%m-%d %H:%M:%S.000")
    rid = 1
    written = 0
    for day in sorted(by_day):
        rows = sorted(by_day[day], key=lambda r: (r["Symbol"], r["DateTimeOpen"]))
        path = os.path.join(args.out, f"candles_{day}.csv")
        with open(path, "w", newline="", encoding="utf-8") as f:
            w = csv.DictWriter(f, fieldnames=cols)
            w.writeheader()
            for r in rows:
                r_full = {"RowId": rid, "DateTimeInsert": now, "Exchange": "Oanda",
                          "NumberOfTrades": "0", "TakerBuyBaseAssetVolume": "0", **r}
                w.writerow(r_full)
                rid += 1
        written += 1
        print(f"wrote {path}  ({len(rows)} rows)")
    print(f"\nDone: {written} daily files in {args.out}")


if __name__ == "__main__":
    main()
