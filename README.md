# TraderBot

A personal algorithmic trading system, developed since 2021:

- a **.NET 8 trading engine** with exchange adapters (OANDA, Alpaca, Coinbase,
  Bitmart, Charles Schwab and others) and pluggable strategies;
- a **data layer** on SQLite for candles, trades and trading pairs;
- an **ASP.NET Core candles API** and a **React chart UI** for candles and trades;
- a **Python research toolkit** for backtesting and parameter search, with
  historical FX and US-stock data included.

Everything except the live exchange adapters builds, tests and runs offline on
Linux, against the bundled historical data.

## Repository layout

| Path | What it is |
| --- | --- |
| `TraderBot/` | The bot: `Bot.cs` entry point, `Exchanges/`, `Strategies/`, `Models/`, `Utils/`. `Trader.sln` is the solution. |
| `DataLayer/` | Business objects, data-access objects (SQLite) and transfer objects. |
| `DataManager/` | Candle collector that polls the forex exchange every 5 minutes and stores the candles. |
| `ServiceManager/` | Keeps `DataManager` and the bot running, restarting them on exit. |
| `CandlesAPI/` | ASP.NET Core API over the database, with Swagger. |
| `CandlesWebApp/` | React + Vite + lightweight-charts UI for candles and trades. |
| `TraderTests/` | MSTest tests. |
| `backtest/` | Python backtests, parameter sweeps and data fetchers, with data in `data_*`. |
| `db/` | SQLite schema and the CSV-to-SQLite candle importer. |
| `vendor/nuget/` | Vendored NuGet packages, so restore needs no network. |

## Requirements

- .NET 8 SDK
- Python 3.12 with `pandas` and `numpy` (`pip install -r backtest/requirements.txt`)
- Node 22 and npm, for the web app

The .NET restore uses only `vendor/nuget` (see `nuget.config`), so no NuGet
access is needed.

## Build and test

```bash
dotnet build TraderBot/Trader.sln
dotnet test TraderTests/TraderTests.csproj
```

## Run the API and chart UI on the bundled data

```bash
python3 db/import_candles.py backtest/data_15m   # creates db/trader.db (one interval per database)
(cd CandlesAPI && dotnet run)                    # http://localhost:5000/swagger
(cd CandlesWebApp && npm ci && npm start)        # http://localhost:3000
```

## Backtests

```bash
cd backtest
python3 backtest.py --day 2026-07-23   # FX scalp strategies; reads data_1min/ by default
python3 backtest.py --rank             # rank strategies across the days run so far
python3 stock_backtest.py              # US-stock intraday strategies on data_stocks/
```

`backtest/README.md` documents the options. `backtest/strategy_spec.md` describes
the Bollinger-breakout strategy that came out of the search.

## Configuration

| Variable | Used by | Purpose |
| --- | --- | --- |
| `TRADER_DB_PATH` | .NET data layer, `db/import_candles.py` | SQLite file. Default: `db/trader.db`. |
| `ALPACA_API_KEY`, `ALPACA_API_SECRET` | Alpaca adapter, `backtest/fetch_alpaca.py` | Alpaca credentials (live use only). |
| `OANDA_API_TOKEN`, `OANDA_ACCOUNT_ID` | OANDA adapter, `backtest/fetch_oanda.py` | OANDA credentials (live use only). |

Other exchange adapters read credentials from the `Auth` table. The repository
contains no credentials. The live adapters and the `fetch_*.py` scripts need
network access and an account; nothing else does.

## Data

`backtest/data_*` holds historical market prices only, with no account or
personal data. They were collected with `backtest/fetch_oanda.py` and
`backtest/fetch_alpaca.py`:

| Folder | Contents |
| --- | --- |
| `data_1min/`, `data_1min_long/` | OANDA 1-minute FX candles with bid/ask, 10 pairs (May–Aug 2026), one file per day and pair (`candles_<day>_<PAIR>.csv`). |
| `data_15m/`, `data_30m/` | OANDA 15- and 30-minute FX candles, 10 pairs (May–Jul 2026), one file per day. |
| `data_stocks/` | 1-minute US stock bars for 50 symbols (Aug 2025 – Aug 2026), one file per symbol and month (`bars_<SYM>_<YYYY-MM>.csv`). |
| `data_ofi/` | Order-flow-imbalance buckets for 5 symbols. |

The 1-minute data is split into small files so that no single file is large.
The loaders accept both layouts, so the single files the fetch scripts write
(`candles_<day>.csv`, `bars_<SYM>.csv`) also work.

The FX folders use the `Candlestick` table's column layout, so
`db/import_candles.py` can load them.

## License

MIT; see `LICENSE`. The vendored packages keep their own licenses, listed in
`vendor/nuget/README.md`.
