# The replay engine

`ReplayEngine/` is a deterministic replay and fill-simulation engine, written
for this project in C#. It pushes recorded candles through strategies one
candle at a time, simulates the fills, and writes a ledger of every trade.

This document states what it is held to, how to check that, and what the check
does not cover.

## Scale

| | |
| --- | --- |
| Data | 10 FX pairs, 78 sessions (2026-05-08 to 2026-08-06, three months), 1-minute candles with bid/ask: 913,446 candles in 780 files (`backtest/data_1min_long`) |
| Strategies | 86 distinct: the 30 of `backtest.py` and the 71 of `sweep.py` (15 are in both) |
| Configurations | 19 (`backtest/parity_matrix.json`): per-day and continuous runs, 1-, 5-, 15- and 60-minute candles, and every feature of the fill model |
| One full run | 506,644,878 fill-simulator steps, 19,499,638 trades |
| Time budget | 30 seconds for load, replay of all 19 configurations and comparison with the reference digests |

Measured on an Intel Core i7-11700F (8 cores, 16 threads), .NET 8.0.34, Linux:
2.5 to 3.3 seconds on 16 threads in twelve of thirteen consecutive runs and
5.9 seconds in the other, and 13 seconds on one thread. The pandas reference
needs 243 seconds of wall time on the same 16 threads, 64 minutes of CPU, for
the same 19.5 million trades.

## The hard problem

The strategies were researched in Python, with pandas computing whole
indicator series at once (`backtest/backtest.py`). An engine that is to stand
in for that research, and later for a live bot fed one candle at a time, must
make *the same trades*. Close is not a useful standard here: a trade either
happens on a candle or it does not, and one that happens a candle later has a
different price, a different exit, and a different set of trades after it.

Two things make "the same trades" hard.

**Floating point.** Every decision is a comparison of two doubles: a close
against a band, a low against a stop level. When the two sides are
mathematically equal or one unit in the last place apart, the outcome depends
on exactly how each side was computed. So the engine has to reproduce the
reference's arithmetic operation for operation, while computing it a
different way (incrementally, with O(window) state, instead of over whole
arrays). What that took:

- *Exponential averages.* pandas updates with two products, a sum and a
  division by `(1 - alpha) + alpha`, skips the update when the value equals
  the average, and derives the centre of mass from `alpha = 1/n` by a formula
  that does not return exactly `n - 1`. A fused multiply-add in the update,
  which a compiler may emit on its own, changed 96,987 of 184,222 values of
  one 12-period average in a test.
- *Rolling mean.* A running sum maintained by Kahan-compensated subtraction
  and addition with separate compensation terms. Replacing it with a plain
  running sum changed 722 trades in 1.2 million.
- *Rolling standard deviation.* Welford's online update with Kahan
  compensation, which pandas 3.1 abandons for a full recomputation of the
  window whenever an update loses about three digits to cancellation. That
  happens twice in the whole dataset, both times in a continuous 1-minute
  run, and without it 42,394 later values of the 20-period deviation differ.
  pandas 2.2 does not have the recomputation, and differs from 3.1 on the
  same number of values.
- *Rounding.* `round()` on a NumPy float is `rint(x * 10^d) / 10^d`. On a
  Python float it rounds the exact decimal expansion. Of 400,000 doubles
  nearest to a two-decimal tie such as 1.115, the two disagreed on 43% (1.115
  itself gives 1.12 and 1.11). The backtester's prices are NumPy floats, so
  the ledger uses the first.

**Order inside a candle.** A candle records where price began, ended and how
far it ranged, not the path. Whether a trailing stop was hit depends on
whether the high or the low came first; whether a trade ends at its stop or
its target depends on which was reached first. The engine cannot know, so it
must decide by rule, and it must decide exactly as the reference does. The
rules are listed under [Fill model](#fill-model).

## The bar

For every configuration and every pair, the engine's ledger and the
reference's ledger are the same bytes.

A ledger line holds each trade's times, direction, strategy, exit reason and
candles held; its prices, pips and P&L rounded as the backtester rounds them;
and the same four numbers unrounded, as the 16 hex digits of their IEEE-754
bit patterns. So equal bytes means every trade is present in both, in the
same order, and equal to the last bit, including in the digits that rounding
would hide.

Current result: **190 of 190 pair ledgers identical; 0 mismatched trades in
19,499,638.**

A second, finer check compares what happens before any fill is simulated:
every candle the engine replays, every indicator value and every strategy's
desired position, against pandas, value by value. Current result: **270,039,164
values compared, 0 differ.**

### Checking it

```bash
dotnet build -c Release ReplayCli/ReplayCli.csproj
R="dotnet ReplayCli/bin/Release/net8.0/replay.dll"
M="--data backtest/data_1min_long --matrix backtest/parity_matrix.json"

# 1. Engine against the recorded reference digests, with the time budget. Seconds; no Python.
$R verify $M --golden backtest/parity_golden.json --budget-seconds 30

# 2. The same result for 1 thread, all threads, and the input files listed in reverse.
$R determinism $M

# 3. The reference itself, run now, against the engine. Minutes.
pip install -r backtest/requirements-parity.txt
python3 backtest/parity.py
python3 backtest/parity.py --level signals
```

`verify` exits 0 only if no ledger differs and the budget is met; it prints

```
PARITY    190 of 190 pair ledgers byte-identical to the reference: 0 mismatched trades in 19,499,638
BUDGET    3.09 s of 30 s allowed: met
```

`dotnet test TraderTests/TraderTests.csproj` runs check 1 as a unit test
(`FullDataset_EveryLedgerMatchesTheReferenceBacktester`) together with the
rule and numeric tests. That test is reported as skipped when
`backtest/data_1min_long` is absent.

### Checking it without the recorded candles

The candle files are about 150 MB of CSV, and a copy of the project may not
include them. For that case the engine writes a synthetic dataset and is held
to the same bar on it:

```bash
# Generate, replay, compare with the reference digests, delete. Seconds; no Python, no data.
$R selfcheck --matrix backtest/parity_matrix.json --golden backtest/parity_golden_synthetic.json --budget-seconds 30

# Or keep the files, and run the reference itself on them. Minutes.
$R synth --out /tmp/synthetic
python3 backtest/parity.py --data /tmp/synthetic --golden backtest/parity_golden_synthetic.json
```

```
PARITY    190 of 190 pair ledgers byte-identical to the reference: 0 mismatched trades in 17,011,237
BUDGET    3.21 s of 30 s allowed: met
```

`ReplayEngine/Data/SyntheticData.cs` produces 10 pairs, 78 sessions and
889,454 one-minute candles in the recorded files' format: a seeded random walk
with an hourly activity profile, slow volatility regimes, occasional jumps,
missing minutes, spread spikes and weekend gaps. It uses only integer
arithmetic and writes prices as exact six-decimal text, so the files, and
therefore the dataset fingerprint that `verify` checks first
(`ae9b11e7...c742`), are the same on every machine. The unit test
`SyntheticDataset_EveryLedgerMatchesTheReferenceBacktester` runs this check
and never skips.

What it does and does not show: the engine and the pandas reference agreed on
every one of 17,011,237 trades on a second dataset, the first time they were
compared on it, with no change to either. It is not market data, and it does
not replace the full-dataset result above, which needs the recorded candles.

Step 1 compares against `backtest/parity_golden.json`, which `parity.py
--write-golden` writes, and only after a run with zero mismatches. Step 3 is
the check that does not rely on a stored file. To see the ledgers themselves,
add `--ledger-dir DIR` to `replay run`; `sha256sum DIR/<config>/<PAIR>.csv` is
the digest that the report and the golden file list for that pair.

When a ledger does differ, `parity.py` writes both versions of it, counts the
trades that differ and prints the first few side by side.

### Does the check catch anything?

A check that has only ever passed proves little, so the engine was broken on
purpose, one change at a time, and each broken build was run through the
check:

| Change to the engine | Caught by | Result |
| --- | --- | --- |
| Target tested before stop when both are in range | trades, `same_bar_stress` | 25,114 trades differ |
| Trailing stop tested before the candle's high is applied | trades, `trail_only` | 69,852 trades differ |
| Stop and trail at the same level reported as "stop" | trades, `stop_equals_trail` | 110,021 trades differ |
| Entry candle allowed to act on the signal as well | trades, `default` | 533,360 trades differ |
| Re-entry block after a stop forgotten | trades, `default` | 852,785 trades differ |
| Stop level computed as `(entry/pip - stop) * pip` | trades, `default` | 41,338 trades differ |
| Gap rule with the wrong threshold | trades, `m1_continuous` | 93 trades differ |
| Cooldown one candle too long | trades, `anti_churn` | 579,100 trades differ |
| Rolling mean as a plain running sum | trades | 722 trades differ |
| Variance never recomputed | signals | 42,394 values differ |
| Fused multiply-add in the exponential average | signals | over half the values of each average differ |
| `>=` for `>` in the Donchian breakout | signals | 370 desired positions differ |
| Resampling bins aligned to the first candle, not midnight | signals | 4,708 of 184,230 candle times differ |

Three things this exercise showed that are worth knowing:

- The first version of the matrix had no configuration in which the hard stop
  and the trailing stop coincide, so the tie rule was untested.
  `stop_equals_trail` was added because of it.
- The fused multiply-add changed most indicator values and **no trades** in
  the two configurations it was tried on. Trade-level parity alone would have
  passed it. That is what the signal-level check is for.
- Two changes made no difference at all on this data and are therefore not
  verified by it: rounding ties to even versus away from zero (the dataset
  has no value that lands exactly on a tie), and dropping the division by
  `(1 - alpha) + alpha` (it is exactly 1 for every period used). Rounding is
  covered instead by unit tests against vectors generated from NumPy that do
  contain ties. The division is kept because pandas performs it; nothing here
  shows that it matters.

## Architecture

```
ReplayEngine/
  Data/        CandleCsv, DataSet, Bars, Resampler, Timestamp, SyntheticData
  Numerics/    Ewm, RollingMean, RollingVariance, RollingExtremum, CumulativeSum,
               DecimalParser, DecimalRound
  Indicators/  IndicatorGraph
  Strategies/  StrategyCatalog
  Execution/   FillSimulator, ExecutionConfig, Trade
  Replay/      ReplayRunner, LedgerWriter, RunConfig, SignalDump
ReplayCli/     the `replay` command
```

**Data.** Candle files are parsed with the engine's own reader. Numbers are
parsed with correct rounding; a row the reader cannot interpret, or two
candles of one pair with the same open time, is an error and never a guess.
A file is one session, named after the earliest day it contains. The dataset's
fingerprint is the SHA-256 of what `sha256sum` prints for its files in name
order.

**Indicators.** Each pair has a dataflow graph of indicator nodes, advanced
once per candle. A strategy asks the graph for the series it needs
(`graph.Ema(9)`, `graph.Std(20)`); asking again returns the same node, so the
30 strategies of the `all` set share 30 indicator nodes. Each node keeps
O(window) state and is only ever given the current candle.

**Strategies.** A strategy is a function called once per candle that returns
the position it wants: long, short or flat. It does not trade.

**Fill simulator.** One per strategy and configuration. It turns changes in
the desired position into orders and fills by the rules below.

**Runner.** Configurations that use the same candles and strategies share one
pass: for each candle, the graph advances, every strategy reports, and every
configuration's simulators react. Pairs run in parallel and share no mutable
state; each pair's ledger is hashed separately and the per-pair digests are
combined in pair order, so the output is the same for any thread count.

Because nothing in a pass is given a candle before its turn, the engine cannot
look ahead. The reference computes over whole arrays and could; that the two
agree on every value therefore also shows that the pandas strategies do not
use future data on this dataset. The one thing the engine reads early is the
next candle's timestamp, to recognise the last candle before a gap, which a
live system would know from the market calendar.

## Fill model

These are the rules of `backtest.py`'s `run_strategy`, which the engine
reproduces. For each candle, in this order:

1. **Risk exits** on an open position. The best price since entry is first
   moved to this candle's favourable extreme; then the adverse extreme is
   tested against the stop. This assumes the favourable extreme came first,
   the worse case for the position. The stop in force is the tighter of the
   hard stop and the trailing stop, reported as the trailing stop when they
   coincide. If stop and target are both within the candle's range, the stop
   wins. An exit fills at its level.
2. **Entry.** An entry decided on the previous candle fills at this candle's
   ask (long) or bid (short), unless the pair is cooling down or the spread
   exceeds the limit; then it is dropped, and decided again if the signal
   persists. A candle that fills an entry does nothing else.
3. **Signal.** The strategy's desired position at this candle's close. Flat
   and wanting a position: enter on the next candle. Holding a position the
   strategy no longer wants, past the minimum hold: close at the bid (long) or
   ask (short), and enter the other way on the next candle if wanted. After a
   stop or target, the same direction is not entered again until the desired
   position has changed.
4. **Gap.** On the last candle before a gap longer than the configured hours,
   close at the bid/ask and cancel any pending entry.

At the end of a run an open position is closed on the last candle.

Levels are `entry ± pips × pip` in binary64, in that order of operations, with
pip 0.01 for yen pairs and 0.0001 otherwise. Pips are `(exit − entry) / pip ×
direction`; P&L is pips × units / 10,000.

Each rule has a unit test built from a few hand-written candles
(`TraderTests/Tests/ReplayFillSimulatorTests.cs`).

## Known limits

- **Verified on one platform.** Linux, x86-64, pandas 3.1.2, NumPy 2.5.5,
  .NET 8.0.34, and Python 3.14 (both datasets) and 3.12 (the synthetic
  dataset: 0 mismatched trades in 17,011,237, in 5.5 minutes of wall time with
  the reference limited to 4 processes on 4 cores). The engine's arithmetic is plain IEEE-754
  binary64 and .NET does not fuse or reorder it, so the engine should give the
  same ledgers on ARM64, but that has not been run. The reference is another
  matter: pandas builds for ARM may fuse multiply-adds, in which case its
  indicator values, and possibly its trades, would differ from the recorded
  digests there.
- **Pinned to a pandas version.** `backtest/requirements-parity.txt` pins the
  versions the digests were recorded with. Against pandas 2.2.3 the four
  configurations tried (`default`, `m5_perday`, `h1_spec_trail_tight` and
  `m1_continuous`) still gave identical ledgers, but 42,394 values of the
  rolling standard deviation in the continuous 1-minute pass differ, so
  agreement on every configuration cannot be assumed for other versions.
- **The fill model is the reference's, including what is questionable in it.**
  Parity means the engine reproduces these; it does not make them right.
  - An entry that fills on the last candle before a gap is carried across the
    gap, because the entry candle skips rule 4. In `h1_spec_trail_tight` that
    is 9 of 34,637 trades; in `m1_continuous`, 299 of 1,394,866.
  - A stop fills at its level even if the candle opened beyond it. Real fills
    would be worse.
  - Stops and targets are tested against the candle's high and low, which are
    mid prices, while entries and signal exits use bid and ask.
- **Results on this data are not evidence of a profitable strategy.** Every
  configuration in the matrix loses money over the three months. The matrix
  exists to exercise the fill model, not to recommend settings.
- **Scope.** FX candles with bid/ask and the strategies of `backtest.py` and
  `sweep.py`. The stock backtests in `backtest/` are not covered, and the
  engine is not yet wired to the live bot.
