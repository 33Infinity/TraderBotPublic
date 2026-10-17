# Forex scalp-strategy backtest / search

Runs a **variety of scalping strategies** across **all symbols** for a **given day**,
emulating a bot that starts flat at the day's open. Re-run it across many days and
the per-day results accumulate so you can rank strategies by **consistency** and pick
the one to implement in the live bot.

## Install

```bash
cd C:/Projects/TraderBot/backtest
pip install -r requirements.txt
```

## Run one day

```bash
# defaults to ~/OneDrive/Desktop/candles.csv, stop 8 / target 12 pips, 10k units
python backtest.py

# explicit
python backtest.py --csv "C:/Users/Krasin/OneDrive/Desktop/candles.csv" \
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
python backtest.py --csv "C:/Projects/TraderBot/backtest/data" \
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

## Notes / assumptions to revisit

- "Start at day open" = indicators warm up **from the day's first bar** (no prior-day
  history), so early bars just build indicators — a faithful emulation of a bot that
  boots flat at open. If you'd rather warm up from the previous day, we can feed prior
  bars for indicator calc only.
- Only one bid/ask snapshot exists per candle, so intrabar stop/target fills use the
  candle High/Low as the extreme proxy and book at the level (resting-order model).
- P&L scales linearly with `--units`; pips are the fair cross-symbol comparison.
