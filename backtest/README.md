# Forex scalp-strategy backtest / search

Runs a **variety of scalping strategies** across **all symbols** for a **given day**,
emulating a bot that starts flat at the day's open. Re-run it across many days and
the per-day results accumulate so you can rank strategies by **consistency** and pick
the one to implement in the live bot.

## Install

```bash
cd backtest
pip install -r requirements.txt
```

## Run one day

```bash
# defaults to every day in data_1min/, stop 8 / target 12 pips, 10k units
python backtest.py

# explicit
python backtest.py --csv 'data_1min/candles_2026-07-27_*.csv' \
                   --day 2026-07-27 --stop-pips 8 --target-pips 12 --units 10000
```

### Anti-churn + spread controls (the tuning knobs)

1-min signals whipsaw and each flip pays the spread. These cut that:

```bash
python backtest.py --min-hold 10 --cooldown 5 --max-spread-pips 2.0
```

- `--min-hold N` — don't allow a SIGNAL exit until a position has been held N bars
  (stops/targets still fire — risk management is never suppressed). Kills whipsaw churn.
- `--cooldown N` — wait N bars after any close before a new entry. Cuts re-entry churn.
- `--max-spread-pips X` — skip entries on bars whose bid/ask spread exceeds X pips
  (0 = off). Automatically drops wide-spread pairs/moments.
- `--continuous` — run the whole period as one series per pair instead of resetting each day;
  with `--flat-gap-hours H`, positions are closed before any gap in the data longer than H hours
  (use 6 to stay flat over weekends).
- `--strategy-set simple|confluence|all|sweep|adaptive` — 15, 15, 30, the 71 strategies of `sweep.py`, or the 4 adaptive ones.
- `--trail-pips X` — trailing stop: exit when price retraces X pips from the best
  point reached (0 = off). **Lets winners run** — pair with `--target-pips 0` to
  uncap them. This is how you capture big trend moves instead of clipping them at a
  fixed target. Only pays off on days that actually trend.

Each run also writes `symbol_report_<day>.csv`: per-symbol **median spread (the tax)**
next to per-symbol trades / pips / P&L, so you can see which pairs are worth trading.

Writes to `output/`:
- `trades_<day>.csv` — every trade with **buy price vs sell price**, pips, pnl, exit reason
- `summary_<day>.csv` — per (strategy, symbol) and per-strategy-ALL aggregates
- `strategy_daily.csv` — **appended** one row per (strategy, day): the cross-day ledger

Run it for each new day's file; `strategy_daily.csv` grows into your search history.

## Run several days at once (the search workflow)

`--csv` accepts a **single file, a folder, or a glob**, so you can point it at all
your daily files at once. Each distinct day is processed separately and recorded in
`strategy_daily.csv` (idempotent — re-running a day replaces its rows, never
duplicates them). Keep the tuning flags **identical across days** for a fair comparison.

```bash
# put your five daily files in one folder, e.g. backtest/data/
python backtest.py --csv data \
                   --min-hold 10 --cooldown 5 --max-spread-pips 2.0 \
                   --stop-pips 10 --target-pips 0 --trail-pips 8
python backtest.py --rank
```

## Rank strategies across all days you've run

```bash
python backtest.py --rank
```

Reads `strategy_daily.csv` and writes `strategy_ranking.csv`, sorted by how often
each strategy was profitable and its mean daily pips, with a `consistency_score`
(`mean_daily_pips × pct_days_profitable ÷ (1 + std_daily_pips)`). That's the list
you scan for a strategy that *consistently* works.

## How trades are priced (honest scalp P&L)

- **Long** enters at **Ask**, exits at **Bid**. **Short** enters at **Bid**, exits at **Ask**.
  Every round-trip pays the real spread — the dominant cost in scalping.
- Entry decisions are made on a bar's **close** and **filled on the next bar** (no look-ahead).
- Stop-loss / take-profit are resting orders in pips, checked intrabar against candle
  High/Low, filled at their level (`--stop-pips` / `--target-pips`; set to 0 to disable
  and rely purely on each strategy's own exits).
- One position at a time per (symbol, strategy); flattened at end of day.
- Pip size = 0.01 for `*_JPY` pairs, else 0.0001.

### Volatility-scaled risk and sizing

Fixed pip distances treat a quiet hour and a news hour alike. These options size the
distances from the market instead; each replaces its `--*-pips` twin:

- `--stop-atr K`, `--target-atr K`, `--trail-atr K`: distance = K × ATR, taken at the bar on
  which the entry was decided (the bar before the fill) and fixed for the life of the trade.
  `--atr-period N` sets the ATR length (default 14). An entry with no positive ATR is skipped.
- `--risk-per-trade X`: size every trade so that its stop distance loses X (in the same
  $-per-pip convention as `--units`). A wide stop then means a small position. Needs a stop.

### More realistic fills

Off by default, so earlier results do not change. Each removes an optimism of the simple model:

- `--gap-fills`: a bar that **opens** beyond a stop or target fills at the open, not at the
  level. Stops slip; targets get the better price.
- `--quote-side-exits`: stops, targets and trails are tested on the side a close trades on
  (bid for longs, ask for shorts), half the bar's closing spread from the mid prices in the
  candle. Without it a long's stop is tested against mid lows although it would be sold at
  the bid. Use it together with `--gap-fills`: on a pair whose spread is wider than the stop,
  the position is then closed at the next open's bid instead of at a level the bid never traded.
- `--no-entry-before-gap`: with `--flat-gap-hours`, do not open a position on the last bar
  before a gap (the simple model carries such an entry over the weekend).
- `--entry-hours START-END`: only enter on bars opening in these UTC hours, e.g. `7-17` for
  London and New York; `22-6` wraps past midnight. Exits are never restricted.

### Adaptive strategies (`--strategy-set adaptive`)

Four strategies that react to the volatility regime instead of fixed thresholds:

- `squeeze_breakout_20`: when the Bollinger bands come back out of the Keltner channel after
  a quiet spell, take the side of the mean the close is on; hold until it crosses the EMA.
- `regime_switch_adx`: follow the 20/50 EMAs when ADX > 25, fade the Bollinger bands when
  ADX < 20, and leave the position alone in between.
- `atr_trend_14_3`: stop-and-reverse on a line trailing 3 ATRs behind the close.
- `donchian_expansion_20`: 20-bar channel breakout, taken only while ATR is above its own
  50-bar average.

## Strategies included (15)

Trend/momentum: `ema_cross_9_21`, `ema_cross_5_13`, `ema_cross_20_50`, `sma_price_20`,
`macd_12_26_9`, `rsi_trend_14`, `bollinger_breakout`, `donchian_breakout_20`,
`momentum_roc_10`.
Mean-reversion: `rsi_reversion_14`, `stoch_reversion_14`, `bollinger_reversion`,
`zscore_reversion_20`, `keltner_reversion`, `vwap_reversion`.

## Add your own strategy ("the more the better")

In `backtest.py`, write a function `df -> desired-position Series` where each bar is
`+1` (want long), `-1` (want short), or `0` (want flat), then register it in the
`STRATEGIES` dict with a warmup bar count. The engine turns state changes into
spread-aware, next-bar-filled trades automatically — no other wiring needed.

## Checked against the replay engine

`backtest.py` is the reference implementation for the C# replay engine in `../ReplayEngine`.
`parity.py` runs both over every configuration in `parity_matrix.json` and requires the two
ledgers of every pair to be the same bytes, down to the bit pattern of each unrounded price:

```bash
python parity.py                   # reference vs engine, trade by trade (minutes)
python parity.py --level signals   # candles, indicators and desired positions, value by value
python parity.py --write-golden    # record the reference digests for `replay verify`
python parity.py --data DIR --golden parity_golden_synthetic.json   # the same check on `replay synth --out DIR` data
python make_test_vectors.py        # regenerate the engine's numeric unit-test vectors
```

The digests depend on the exact arithmetic of the pandas version in use, so the parity check is
pinned: `pip install -r requirements-parity.txt`. Details in `../docs/replay-engine.md`.

## Notes / assumptions to revisit

- "Start at day open" = indicators warm up **from the day's first bar** (no prior-day
  history), so early bars just build indicators — a faithful emulation of a bot that
  boots flat at open. If you'd rather warm up from the previous day, we can feed prior
  bars for indicator calc only.
- Only one bid/ask snapshot exists per candle, so intrabar stop/target fills use the
  candle High/Low as the extreme proxy and book at the level (resting-order model).
- P&L scales linearly with `--units`; pips are the fair cross-symbol comparison.
