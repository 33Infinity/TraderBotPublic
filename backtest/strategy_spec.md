# Strategy spec: Bollinger Breakout (bbbreak_20_2.5)

The strategy that survived the full search: 5-min exhausted (0/213), 15/30-min
dead (1/210 each), high-win-rate reversion collapsed out-of-sample. This one
strengthened with more data and held across two independent 3-month regimes.

## Backtest performance (OANDA, 6 months Feb–Jul 2026, real bid/ask spreads)
- **+1,174 pips** over 6 months across 7 pairs
- Win rate **47%** (a breakout profile — winners are ~2.4× losers, so it wins on size, not frequency)
- Max drawdown **−69 pips**, **return/drawdown ≈ 17**
- Profitable in **both** halves (Feb–Apr +770 / May–Jul +405) — passed the regime check
- Positive on **6 of 7** tradeable pairs (only NZD_USD negative)

## Timeframe
- **60-minute (H1) candles.** (15/30/5-min all tested worse; 60 is the sweet spot.)

## Instrument set
- Trade the tight-spread majors: **USD_JPY, GBP_USD, EUR_USD, USD_CAD, USD_CHF, AUD_USD, NZD_USD**.
- **Exclude EUR_JPY, GBP_JPY, USD_MXN** — spreads (2.7 / 3.1 / 45 pips) are too wide; the
  spread filter below drops them automatically.

## Indicator
- **Bollinger Bands**: 20-period simple moving average of the close, ± **2.5** standard deviations.
  - `mid = SMA(close, 20)`
  - `upper = mid + 2.5 * stdev(close, 20)`
  - `lower = mid - 2.5 * stdev(close, 20)`

## Entry (breakout)
- **Long** when a candle **closes above the upper band**.
- **Short** when a candle **closes below the lower band**.
- Fill on the **next** candle (no look-ahead): buy at the **ask**, sell (short) at the **bid**.

## Exit (whichever triggers first)
- **Trailing stop: 6 pips** from the best price reached since entry (this is the primary exit —
  it lets winners run and cuts losers fast).
- **Hard stop: 8 pips** from entry (initial protection before the trail ratchets up).
- Price closing back **inside the bands** flags the trend as over; combined with the trailing
  stop, the trade is closed.
- (No fixed take-profit — capping winners is what breaks a breakout strategy.)

## Filters / rules
- **Spread filter:** skip any entry when that bar's bid/ask spread exceeds **2 pips**.
- **Min hold:** 2 bars before a signal-based (band re-entry) exit; stops/trail always active.
- **Cooldown:** 1 bar after a close before re-entering the same pair.
- **Weekends:** flatten before any gap > 6 hours; never hold a position over the weekend.
- **One position at a time per pair.**
- Pip size: 0.01 for JPY pairs, 0.0001 otherwise.

## Position sizing (IMPORTANT — read before going live)
- This strategy can hold **several pairs at once**, and the majors are correlated (many are USD
  crosses). Size by **total portfolio risk, NOT 2% per trade.** With up to ~7 concurrent
  correlated positions, risk **~0.25–0.5% per trade** so total simultaneous exposure stays sane.
- Sizing off the 8-pip hard stop: risk-per-trade $ = account × 0.003; units = risk$ / (8 pips × pip value).

## Honest caveats
- **It's a trend/breakout strategy** — it will have losing stretches in range-bound markets
  (expect 10–12-trade losing streaks). The May–Jul half (+405) was much weaker than Feb–Apr
  (+770); you must be able to sit through the flat periods.
- **Backtest ≠ live.** Real slippage and your actual OANDA spread will shave these numbers.
  Forward-test on the demo account for several weeks before risking real money.
- **Sub-50% win rate is normal and correct here** — do not "fix" it by adding a take-profit or
  tightening entries; that's exactly what killed the other strategies.

## Reproduce
The headline numbers above come from six months of data (`data_oanda`, Feb–Jul 2026), of which
this repository bundles the last three as 1-minute candles (`data_1min_long`, May 8 – Aug 6).
On the bundled data, aggregated to H1:
```
python backtest.py --csv data_1min_long --timeframe 60 --continuous --flat-gap-hours 6 \
    --strategy-set sweep \
    --min-hold 2 --cooldown 1 --max-spread-pips 2.0 --stop-pips 8 --target-pips 0 --trail-pips 6
```
`bbbreak_20_2.5` is one of the 71 strategies of the `sweep` set. The replay engine runs the same
configuration as `h1_spec_trail_tight` in `parity_matrix.json` and produces the identical ledger
(see `../docs/replay-engine.md`).
