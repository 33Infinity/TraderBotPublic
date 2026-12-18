using Trader.Replay.Execution;

namespace TraderTests.Tests
{
    /// <summary>
    /// The fill simulator's rules, one hand-built candle sequence per rule.
    /// Prices are for a pair with a 0.0001 pip; candles are one minute apart.
    /// </summary>
    [TestClass]
    public class ReplayFillSimulatorTests
    {
        private const double Pip = 0.0001;

        /// <summary>A candle: high, low, and a bid/ask one pip apart around <paramref name="mid"/>.</summary>
        private readonly record struct Candle(double High, double Low, double Mid, double Spread = 1.0)
        {
            public double Bid => Mid - Spread * Pip / 2;
            public double Ask => Mid + Spread * Pip / 2;
            public static Candle Flat(double mid) => new(mid + 0.5 * Pip, mid - 0.5 * Pip, mid);
        }

        private static List<Trade> Simulate(ExecutionConfig config, Candle[] candles, int[] desired,
            Func<int, bool>? gapAfter = null)
        {
            var trades = new List<Trade>();
            var simulator = new FillSimulator(config, Pip, trades);
            for (var i = 0; i < candles.Length; i++)
                simulator.OnBar(i, i * 60L, candles[i].High, candles[i].Low, candles[i].Bid, candles[i].Ask,
                    desired[i], gapAfter?.Invoke(i) ?? false);
            simulator.Finish();
            return trades;
        }

        private static Candle[] Flats(int count, double mid = 1.1000) =>
            Enumerable.Range(0, count).Select(_ => Candle.Flat(mid)).ToArray();

        [TestMethod]
        public void Entry_FillsOnTheNextCandle_LongAtAsk_AndSignalExitAtBid()
        {
            var candles = new[] { Candle.Flat(1.1000), Candle.Flat(1.1010), Candle.Flat(1.1020), Candle.Flat(1.1030) };
            var trades = Simulate(new ExecutionConfig(), candles, new[] { 1, 1, 0, 0 });

            Assert.HasCount(1, trades);
            var t = trades[0];
            Assert.AreEqual(1, t.Direction);
            Assert.AreEqual(60L, t.EntryTime);                 // decided on candle 0, filled on candle 1
            Assert.AreEqual(candles[1].Ask, t.EntryPrice);
            Assert.AreEqual(120L, t.ExitTime);                 // the signal dropped at candle 2's close
            Assert.AreEqual(candles[2].Bid, t.ExitPrice);
            Assert.AreEqual(ExitReason.Signal, t.Reason);
            Assert.AreEqual(1, t.BarsHeld);
        }

        [TestMethod]
        public void Entry_ShortFillsAtBid_AndExitsAtAsk()
        {
            var candles = new[] { Candle.Flat(1.1000), Candle.Flat(1.1010), Candle.Flat(1.1010) };
            var t = Simulate(new ExecutionConfig(), candles, new[] { -1, -1, 0 }).Single();
            Assert.AreEqual(-1, t.Direction);
            Assert.AreEqual(candles[1].Bid, t.EntryPrice);
            Assert.AreEqual(candles[2].Ask, t.ExitPrice);
            Assert.IsLessThan(0, t.Pips, "a round trip that goes nowhere pays the spread");
        }

        [TestMethod]
        public void EntryCandle_CannotAlsoExit()
        {
            // Candle 1 fills the entry and ranges far through the stop; the stop is first tested on candle 2.
            var candles = new[]
            {
                Candle.Flat(1.1000),
                new Candle(1.1050, 1.0900, 1.1000),
                new Candle(1.1001, 1.0990, 1.1000),
            };
            var t = Simulate(new ExecutionConfig { StopPips = 5 }, candles, new[] { 1, 1, 1 }).Single();
            Assert.AreEqual(120L, t.ExitTime);
            Assert.AreEqual(ExitReason.Stop, t.Reason);
            Assert.AreEqual(candles[1].Ask - 5 * Pip, t.ExitPrice);
        }

        [TestMethod]
        public void StopAndTargetInOneCandle_StopWins()
        {
            var candles = new[] { Candle.Flat(1.1000), Candle.Flat(1.1000), new Candle(1.1100, 1.0900, 1.1000) };
            var t = Simulate(new ExecutionConfig { StopPips = 5, TargetPips = 5 }, candles, new[] { 1, 1, 1 }).Single();
            Assert.AreEqual(ExitReason.Stop, t.Reason);
        }

        [TestMethod]
        public void Target_FillsAtItsLevel()
        {
            var candles = new[] { Candle.Flat(1.1000), Candle.Flat(1.1000), new Candle(1.1100, 1.0999, 1.1050) };
            var t = Simulate(new ExecutionConfig { StopPips = 5, TargetPips = 5 }, candles, new[] { 1, 1, 1 }).Single();
            Assert.AreEqual(ExitReason.Target, t.Reason);
            Assert.AreEqual(candles[1].Ask + 5 * Pip, t.ExitPrice);
        }

        [TestMethod]
        public void TrailingStop_RatchetsOnTheCandlesOwnHighBeforeItsLowIsTested()
        {
            // Candle 2 makes a new high 20 pips up and a low only 3 pips under that high.
            // With a 2-pip trail the favourable extreme is assumed first, so the trail is hit inside the same candle.
            var candles = new[] { Candle.Flat(1.1000), Candle.Flat(1.1000), new Candle(1.1020, 1.1017, 1.1018) };
            var t = Simulate(new ExecutionConfig { TrailPips = 2 }, candles, new[] { 1, 1, 1 }).Single();
            Assert.AreEqual(ExitReason.Trail, t.Reason);
            Assert.AreEqual(1.1020 - 2 * Pip, t.ExitPrice);
            Assert.AreEqual(120L, t.ExitTime);
        }

        [TestMethod]
        public void HardStopAndTrailAtTheSameLevel_IsReportedAsTrail()
        {
            // Before price has moved in favour, a trail the size of the stop sits exactly on it.
            var candles = new[] { Candle.Flat(1.1000), Candle.Flat(1.1000), new Candle(1.1000, 1.0900, 1.0950) };
            var t = Simulate(new ExecutionConfig { StopPips = 5, TrailPips = 5 }, candles, new[] { 1, 1, 1 }).Single();
            Assert.AreEqual(ExitReason.Trail, t.Reason);
            Assert.AreEqual(candles[1].Ask - 5 * Pip, t.ExitPrice);
        }

        [TestMethod]
        public void TheTighterOfHardStopAndTrailIsInForce()
        {
            var down = new[] { Candle.Flat(1.1000), Candle.Flat(1.1000), new Candle(1.1000, 1.0900, 1.0950) };
            var wideTrail = Simulate(new ExecutionConfig { StopPips = 5, TrailPips = 9 }, down, new[] { 1, 1, 1 }).Single();
            Assert.AreEqual(ExitReason.Stop, wideTrail.Reason);
            Assert.AreEqual(down[1].Ask - 5 * Pip, wideTrail.ExitPrice);

            var tightTrail = Simulate(new ExecutionConfig { StopPips = 9, TrailPips = 5 }, down, new[] { 1, 1, 1 }).Single();
            Assert.AreEqual(ExitReason.Trail, tightTrail.Reason);
            Assert.AreEqual(down[1].Ask - 5 * Pip, tightTrail.ExitPrice);
        }

        [TestMethod]
        public void ShortSide_MirrorsStopsTrailsAndTargets()
        {
            var up = new[] { Candle.Flat(1.1000), Candle.Flat(1.1000), new Candle(1.1100, 1.0999, 1.1050) };
            var stopped = Simulate(new ExecutionConfig { StopPips = 5, TargetPips = 5 }, up, new[] { -1, -1, -1 }).Single();
            Assert.AreEqual(ExitReason.Stop, stopped.Reason);
            Assert.AreEqual(up[1].Bid + 5 * Pip, stopped.ExitPrice);

            var falling = new[] { Candle.Flat(1.1000), Candle.Flat(1.1000), new Candle(1.0983, 1.0980, 1.0981) };
            var trailed = Simulate(new ExecutionConfig { TrailPips = 2 }, falling, new[] { -1, -1, -1 }).Single();
            Assert.AreEqual(ExitReason.Trail, trailed.Reason);
            Assert.AreEqual(1.0980 + 2 * Pip, trailed.ExitPrice);

            var target = Simulate(new ExecutionConfig { TargetPips = 5 }, falling, new[] { -1, -1, -1 }).Single();
            Assert.AreEqual(ExitReason.Target, target.Reason);
            Assert.AreEqual(falling[1].Bid - 5 * Pip, target.ExitPrice);
        }

        [TestMethod]
        public void AfterAStop_TheSameDirectionWaitsForTheSignalToChange()
        {
            var candles = new[]
            {
                Candle.Flat(1.1000), Candle.Flat(1.1000),
                new Candle(1.1000, 1.0900, 1.0950),            // stopped out
                Candle.Flat(1.0950), Candle.Flat(1.0950),      // still wants long: blocked
                Candle.Flat(1.0950),                           // goes flat: unblocked
                Candle.Flat(1.0950), Candle.Flat(1.0950),      // wants long again: enters on the last candle
            };
            var trades = Simulate(new ExecutionConfig { StopPips = 5 }, candles, new[] { 1, 1, 1, 1, 1, 0, 1, 1 });
            Assert.HasCount(2, trades);
            Assert.AreEqual(ExitReason.Stop, trades[0].Reason);
            Assert.AreEqual(7 * 60L, trades[1].EntryTime);
        }

        [TestMethod]
        public void MinHold_DelaysSignalExitsButNotStops()
        {
            var quiet = Flats(8);
            var held = Simulate(new ExecutionConfig { MinHold = 4 }, quiet, new[] { 1, 0, 0, 0, 0, 0, 0, 0 }).Single();
            Assert.AreEqual(60L, held.EntryTime);
            Assert.AreEqual(4, held.BarsHeld);
            Assert.AreEqual(ExitReason.Signal, held.Reason);

            var crash = new[] { Candle.Flat(1.1000), Candle.Flat(1.1000), new Candle(1.1000, 1.0900, 1.0950), Candle.Flat(1.0950) };
            var stopped = Simulate(new ExecutionConfig { MinHold = 4, StopPips = 5 }, crash, new[] { 1, 1, 1, 1 }).Single();
            Assert.AreEqual(ExitReason.Stop, stopped.Reason);
            Assert.AreEqual(1, stopped.BarsHeld);
        }

        [TestMethod]
        public void Cooldown_DropsTheEntryAndItIsDecidedAgain()
        {
            // Long until candle 2, then short from candle 2's close. Without a cooldown the short fills on candle 3.
            var desired = new[] { 1, 1, -1, -1, -1, -1, -1, -1 };
            var immediate = Simulate(new ExecutionConfig(), Flats(8), desired);
            Assert.AreEqual(3 * 60L, immediate[1].EntryTime);

            // Closed on candle 2 with a 3-candle cooldown: entries on candles 3 and 4 are dropped, candle 5 fills.
            var cooled = Simulate(new ExecutionConfig { Cooldown = 3 }, Flats(8), desired);
            Assert.AreEqual(5 * 60L, cooled[1].EntryTime);
        }

        [TestMethod]
        public void SpreadFilter_SkipsEntriesOnWideCandles_UsingTheRecordedSpread()
        {
            var candles = new[]
            {
                Candle.Flat(1.1000),
                new Candle(1.1005, 1.0995, 1.1000, Spread: 3.0),     // too wide: entry dropped
                Candle.Flat(1.1000),                                  // fills here instead
                Candle.Flat(1.1000),
            };
            var config = new ExecutionConfig { MaxSpreadPips = 2.0, AssumedSpreadPips = 0.5 };
            var t = Simulate(config, candles, new[] { 1, 1, 1, 1 }).Single();
            Assert.AreEqual(2 * 60L, t.EntryTime);
            // The fill itself uses the assumed half-pip spread around the mid.
            Assert.AreEqual((candles[2].Ask + candles[2].Bid) / 2.0 + 0.5 * Pip / 2.0, t.EntryPrice);
        }

        [TestMethod]
        public void Gap_ClosesThePositionAndCancelsThePendingEntry()
        {
            var trades = Simulate(new ExecutionConfig { FlatGapHours = 6 }, Flats(6), new[] { 1, 1, 1, 1, 1, 1 },
                gapAfter: i => i == 2);
            Assert.HasCount(2, trades);
            Assert.AreEqual(ExitReason.Gap, trades[0].Reason);
            Assert.AreEqual(2 * 60L, trades[0].ExitTime);
            // The entry that would have been pending over the gap is cancelled; it is decided again on candle 3.
            Assert.AreEqual(4 * 60L, trades[1].EntryTime);
        }

        [TestMethod]
        public void Gap_AnEntryFilledOnTheLastCandleBeforeTheGapIsCarriedAcrossIt()
        {
            // Rule 2: the candle that fills an entry does nothing else, including the gap rule.
            // This reproduces the reference backtester; see docs/replay-engine.md, "Known limits".
            var trades = Simulate(new ExecutionConfig { FlatGapHours = 6 }, Flats(4), new[] { 1, 1, 1, 1 },
                gapAfter: i => i == 1);
            var t = trades.Single();
            Assert.AreEqual(60L, t.EntryTime);
            Assert.AreEqual(ExitReason.EndOfRun, t.Reason);
        }

        [TestMethod]
        public void EndOfRun_ClosesAtTheLastCandle_UnlessDisabled()
        {
            var candles = Flats(3);
            var t = Simulate(new ExecutionConfig(), candles, new[] { 1, 1, 1 }).Single();
            Assert.AreEqual(ExitReason.EndOfRun, t.Reason);
            Assert.AreEqual(candles[2].Bid, t.ExitPrice);
            Assert.IsEmpty(Simulate(new ExecutionConfig { FlattenAtEnd = false }, candles, new[] { 1, 1, 1 }));
        }

        [TestMethod]
        public void Pips_AreMeasuredInThePairsPip_AndPnlScalesWithUnits()
        {
            var candles = new[] { Candle.Flat(1.1000), Candle.Flat(1.1000), Candle.Flat(1.1010) };
            var t = Simulate(new ExecutionConfig { Units = 25000 }, candles, new[] { 1, 0, 0 }).Single();
            Assert.AreEqual((candles[2].Bid - candles[1].Ask) / Pip * 1, t.Pips);
            Assert.AreEqual(t.Pips * 2.5, t.Pnl);
            Assert.AreEqual(0.01, FillSimulator.PipSize("usd_jpy"));
            Assert.AreEqual(0.0001, FillSimulator.PipSize("EUR_USD"));
        }
    }
}
