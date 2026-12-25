# TraderBot

A personal algorithmic trading system, developed since 2021. Its core is a
**deterministic replay and fill-simulation engine**, written for this project
in C#: it pushes recorded 1-minute candles through strategies one candle at a
time, simulates the fills, and writes a ledger of every trade.

## The engine, and what it is held to

**Scale.** 10 FX pairs, three months of 1-minute bid/ask candles (913,446
candles, 2026-05-08 to 2026-08-06), 86 strategies, 19 configurations of the
fill model: 506.6 million fill-simulator steps and 19.5 million trades per
full run. **Time budget: 30 seconds** to load the data, replay everything and
check it; measured, about 3 seconds on 16 threads and 13 seconds on one
(Core i7-11700F).

**The hard problem.** The strategies were researched in Python with pandas
(`backtest/backtest.py`), which computes whole indicator series at once. The
engine computes the same things incrementally, a candle at a time, and has to
make *exactly the same trades*:

- *Bit-exact under floating point.* Every decision compares two doubles: a
  close against a band, a low against a stop level. When they are a last bit
  apart, the outcome depends on precisely how each was computed, so the engine
  reproduces pandas' arithmetic operation for operation: its exponential
  average recurrence, its Kahan-compensated rolling mean, its Welford rolling
  variance including the full-window recomputation that pandas triggers twice
  in this entire dataset, and NumPy's multiply-round-divide rounding.
- *Order inside a candle.* A candle does not record whether its high or its
  low came first. Whether a trailing stop was hit, and whether a trade ended
  at its stop or its target, is decided by rule, and the rules must match.

**The bar.** For every configuration and every pair, the engine's ledger and
the reference's are the same bytes. Each ledger line carries the trade's
unrounded prices and pips as IEEE-754 bit patterns, so "the same bytes" means
every trade agrees to the last bit.

Current result: **190 of 190 pair ledgers identical: 0 mismatched trades in
19,499,638.** Before any fill is simulated, the candles, indicator values and
desired positions also agree with pandas: 270,039,164 values, 0 differ.

Check it:

```bash
dotnet build -c Release ReplayCli/ReplayCli.csproj
dotnet ReplayCli/bin/Release/net8.0/replay.dll verify --data backtest/data_1min_long \
    --matrix backtest/parity_matrix.json --golden backtest/parity_golden.json --budget-seconds 30
```

```
PARITY    190 of 190 pair ledgers byte-identical to the reference: 0 mismatched trades in 19,499,638
BUDGET    3.09 s of 30 s allowed: met
```

That compares against digests recorded from the reference. To run the
reference itself against the engine (about four minutes on 16 cores):

```bash
pip install -r backtest/requirements-parity.txt
python3 backtest/parity.py
```

**Without the recorded candles.** The candle files are large and a copy of
this project may come without them. The engine can then write a synthetic
dataset of the same shape (10 pairs, 78 sessions, 889,454 one-minute candles;
a seeded random walk in integer arithmetic, so the files are the same bytes on
every machine) and hold itself to the same bar on that. The reference was run
on those files too, and its digests are in
`backtest/parity_golden_synthetic.json`:

```bash
dotnet ReplayCli/bin/Release/net8.0/replay.dll selfcheck \
    --matrix backtest/parity_matrix.json --golden backtest/parity_golden_synthetic.json --budget-seconds 30
```

```
PARITY    190 of 190 pair ledgers byte-identical to the reference: 0 mismatched trades in 17,011,237
BUDGET    3.21 s of 30 s allowed: met
```

This is a second dataset on which engine and reference agree trade for trade;
it is not market data, and the figures under *Scale* above are for the
recorded candles.

[docs/replay-engine.md](docs/replay-engine.md) has the fill rules, the
architecture, the results of breaking the engine on purpose to see whether the
check notices, and the limits. The main ones: the result is verified on Linux
x86-64 with one pinned pandas version; the fill model is the reference's,
including its simplifications; and every configuration in the test matrix
loses money on this data, so none of this is evidence of a profitable
strategy.

## Around the engine

- a **.NET 8 trading bot** with exchange adapters (OANDA, Alpaca, Coinbase,
  Bitmart, Charles Schwab and others) and its own live strategies. The replay
  engine is not yet wired into it;
- a **data layer** on SQLite for candles, trades and trading pairs;
- an **ASP.NET Core candles API** and a **React chart UI** for candles and trades;
- a **Python research toolkit** for backtesting and parameter search, which is
  also the engine's reference implementation, with historical FX and US-stock
  data included.

Everything except the live exchange adapters builds, tests and runs offline on
Linux, against the bundled historical data.

## Repository layout

| Path | What it is |
| --- | --- |
| `ReplayEngine/` | The replay engine: candle reader, streaming numerics and indicators, strategies, fill simulator, ledger. No package dependencies. |
| `ReplayCli/` | The `replay` command: `run`, `verify`, `determinism`, `dump`. |
| `docs/` | `replay-engine.md`: the engine's specification, checks and limits. |
| `TraderBot/` | The bot: `Bot.cs` entry point, `Exchanges/`, `Strategies/`, `Models/`, `Utils/`. `Trader.sln` is the solution. |
| `DataLayer/` | Business objects, data-access objects (SQLite) and transfer objects. |
| `DataManager/` | Candle collector that polls the forex exchange every 5 minutes and stores the candles. |
| `ServiceManager/` | Keeps `DataManager` and the bot running, restarting them on exit. |
| `CandlesAPI/` | ASP.NET Core API over the database, with Swagger. |
| `CandlesWebApp/` | React + Vite + lightweight-charts UI for candles and trades. |
| `TraderTests/` | MSTest tests: the engine's numerics, fill rules and full-dataset parity, and the data layer. |
| `backtest/` | Python backtests, parameter sweeps and data fetchers, with data in `data_*`; `parity.py` checks the engine against `backtest.py`. |
| `db/` | SQLite schema and the CSV-to-SQLite candle importer. |
| `vendor/nuget/` | Vendored NuGet packages, so restore needs no network. |

## Requirements

- .NET 8 SDK
- Python 3.12 or later with `pandas` and `numpy` (`pip install -r backtest/requirements.txt`; for the parity check, the pinned `backtest/requirements-parity.txt`)
- Node 22 and npm, for the web app

The .NET restore uses only `vendor/nuget` (see `nuget.config`), so no NuGet
access is needed.

## Build and test

```bash
dotnet build TraderBot/Trader.sln
dotnet test TraderTests/TraderTests.csproj
```

The tests include the full-dataset parity check, so they take about ten seconds.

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
