#!/usr/bin/env python3
"""Load Candlestick-format CSV exports into the SQLite database.

The CSVs under backtest/data_1min, data_1min_long, data_15m and data_30m are
exports of the Candlestick table (header: RowId, DateTimeInsert, Exchange,
Symbol, DateTimeOpen, ...). This loads them into the same SQLite database the
.NET data layer uses, so CandlesAPI and the web app have data to serve offline.

Usage:
    python3 db/import_candles.py backtest/data_1min_long
    python3 db/import_candles.py --db /tmp/trader.db backtest/data_15m/candles_2026-05-03.csv

Database: --db, else $TRADER_DB_PATH, else db/trader.db next to this script.
RowId is reassigned by the database. Rows already present (same Exchange,
Symbol, DateTimeOpen and DateTimeClose) are skipped, so re-running is safe.
Keep one candle interval per database: the table has no interval column.
"""
import argparse
import csv
import os
import sqlite3
import sys
from datetime import datetime
from pathlib import Path

HERE = Path(__file__).resolve().parent
SCHEMA = HERE / "schema.sql"
COLUMNS = ["DateTimeInsert", "Exchange", "Symbol", "DateTimeOpen", "DateTimeClose",
           "Opening", "Closing", "Low", "High", "Volume", "Bid", "Ask",
           "NumberOfTrades", "TakerBuyBaseAssetVolume"]
DATE_COLUMNS = {"DateTimeInsert", "DateTimeOpen", "DateTimeClose"}
TEXT_COLUMNS = {"Exchange", "Symbol"} | DATE_COLUMNS
INSERT_SQL = (
    f"INSERT INTO Candlestick ({', '.join(COLUMNS)}) "
    f"SELECT {', '.join('?' for _ in COLUMNS)} "
    "WHERE NOT EXISTS (SELECT 1 FROM Candlestick WHERE Exchange = ? AND Symbol = ? "
    "AND DateTimeOpen = ? AND DateTimeClose = ?)"
)


def to_db_datetime(value: str) -> str:
    """'2026-05-03 21:00:00.000' or ISO-8601 -> '2026-05-03 21:00:00' (the stored format)."""
    value = value.strip()
    try:
        return datetime.fromisoformat(value.replace("Z", "+00:00")).strftime("%Y-%m-%d %H:%M:%S")
    except ValueError:
        return value


def convert(name: str, value: str):
    if value == "" or value.upper() == "NULL":
        return None
    if name in DATE_COLUMNS:
        return to_db_datetime(value)
    if name in TEXT_COLUMNS:
        return value
    return float(value)


def csv_files(paths):
    for p in map(Path, paths):
        if p.is_dir():
            yield from sorted(p.glob("*.csv"))
        elif p.is_file():
            yield p
        else:
            sys.exit(f"Not found: {p}")


def import_file(conn: sqlite3.Connection, path: Path) -> tuple[int, int]:
    with path.open(newline="", encoding="utf-8-sig") as f:
        reader = csv.DictReader(f)
        missing = [c for c in COLUMNS if c not in (reader.fieldnames or [])]
        if missing:
            print(f"  skip {path.name}: not a Candlestick export (missing {', '.join(missing)})")
            return 0, 0
        rows = 0
        before = conn.total_changes
        for record in reader:
            values = [convert(c, record[c]) for c in COLUMNS]
            key = [values[COLUMNS.index(c)] for c in ("Exchange", "Symbol", "DateTimeOpen", "DateTimeClose")]
            conn.execute(INSERT_SQL, values + key)
            rows += 1
        return rows, conn.total_changes - before


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("paths", nargs="+", help="CSV files or folders of CSV files")
    parser.add_argument("--db", help="SQLite database file (default: $TRADER_DB_PATH or db/trader.db)")
    args = parser.parse_args()

    db_path = Path(args.db or os.environ.get("TRADER_DB_PATH") or HERE / "trader.db").resolve()
    conn = sqlite3.connect(db_path)
    conn.executescript(SCHEMA.read_text(encoding="utf-8"))

    total_rows = total_added = 0
    for path in csv_files(args.paths):
        with conn:  # one transaction per file
            rows, added = import_file(conn, path)
        total_rows += rows
        total_added += added
        if rows:
            print(f"  {path.name}: {added}/{rows} rows added")
    count = conn.execute("SELECT COUNT(*) FROM Candlestick").fetchone()[0]
    conn.close()
    print(f"Done: {total_added} of {total_rows} rows added; {count} candles in {db_path}")


if __name__ == "__main__":
    main()
