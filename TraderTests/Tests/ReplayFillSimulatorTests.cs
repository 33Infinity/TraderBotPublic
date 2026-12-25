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
            /// <summary>The open; the mid unless set.</summary>
            public double? OpenAt { get; init; }
            public double Open => OpenAt ?? Mid;
            public double Bid => Mid - Spread * Pip / 2;
            public double Ask => Mid + Spread * Pip / 2;
            public static Candle Flat(double mid) => new(mid + 0.5 * Pip, mid - 0.5 * Pip, mid);
        }

        private static List<Trade> Simulate(ExecutionConfig config, Candle[] candles, int[] desired,
            Func<int, bool>? gapAfter = null, double[]? atr = null, long secondsPerCandle = 60L)
        {
            var trades = new List<Trade>();
            var simulator = new FillSimulator(config, Pip, trades);
            for (var i = 0; i < candles.Length; i++)
                simulator.OnBar(i, i * secondsPerCandle, candles[i].Open, candles[i].High, candles[i].Low,
                    candles[i].Bid, candles[i].Ask, desired[i], gapAfter?.Invoke(i) ?? false,
                    atr is null || i == 0 ? double.NaN : atr[i - 1]);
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

        // ---- volatility-scaled risk ---------------------------------------

        [TestMethod]
        public void AtrDistances_UseTheAtrOfTheCandleTheEntryWasDecidedOn()
        {
            // ATR is 4 pips when the entry is decided (candle 0) and 40 on the entry candle itself.
            var atr = new[] { 4 * Pip, 40 * Pip, 40 * Pip, 40 * Pip };
            var candles = new[]
            {
                Candle.Flat(1.1000), Candle.Flat(1.1000),
                new Candle(1.1002, 1.0990, 1.1000),      // 10 pips down: beyond 2 x 4 pips, inside 2 x 40
                Candle.Flat(1.1000),
            };
            var t = Simulate(new ExecutionConfig { StopAtr = 2 }, candles, new[] { 1, 1, 1, 1 }, atr: atr).First();
            Assert.AreEqual(ExitReason.Stop, t.Reason);
            Assert.AreEqual(candles[1].Ask - 2 * (4 * Pip), t.ExitPrice);
        }

        [TestMethod]
        public void AtrDistances_TargetAndTrailScaleTheSameWay()
        {
            var atr = Enumerable.Repeat(5 * Pip, 4).ToArray();
            var up = new[] { Candle.Flat(1.1000), Candle.Flat(1.1000), new Candle(1.1020, 1.0999, 1.1010), Candle.Flat(1.1010) };
            var target = Simulate(new ExecutionConfig { TargetAtr = 3 }, up, new[] { 1, 1, 1, 1 }, atr: atr).First();
            Assert.AreEqual(ExitReason.Target, target.Reason);
            Assert.AreEqual(up[1].Ask + 3 * (5 * Pip), target.ExitPrice);

            // Up 20 pips then back 12 within one candle: a 2-ATR (10 pip) trail from the high is hit.
            var spike = new[] { Candle.Flat(1.1000), Candle.Flat(1.1000), new Candle(1.1020, 1.1008, 1.1010), Candle.Flat(1.1010) };
            var trail = Simulate(new ExecutionConfig { TrailAtr = 2 }, spike, new[] { 1, 1, 1, 1 }, atr: atr).First();
            Assert.AreEqual(ExitReason.Trail, trail.Reason);
            Assert.AreEqual(1.1020 - 2 * (5 * Pip), trail.ExitPrice);
        }

        [TestMethod]
        public void AtrDistances_AnEntryWithNoUsableAtrIsDropped()
        {
            var config = new ExecutionConfig { StopAtr = 2 };
            Assert.IsEmpty(Simulate(config, Flats(3), new[] { 1, 0, 0 }, atr: new[] { double.NaN, 1, 1 }));
            Assert.IsEmpty(Simulate(config, Flats(3), new[] { 1, 0, 0 }, atr: new[] { 0.0, 1, 1 }));
            Assert.HasCount(1, Simulate(config, Flats(3), new[] { 1, 0, 0 }, atr: new[] { Pip, 1, 1 }));
        }

        [TestMethod]
        public void RiskSizing_AStoppedTradeLosesTheConfiguredAmount()
        {
            var candles = new[] { Candle.Flat(1.1000), Candle.Flat(1.1000), new Candle(1.1001, 1.0980, 1.0990) };
            var t = Simulate(new ExecutionConfig { StopPips = 8, RiskPerTrade = 50 }, candles, new[] { 1, 1, 1 }).Single();
            Assert.AreEqual(ExitReason.Stop, t.Reason);
            Assert.AreEqual(-50.0, t.Pnl, 1e-9);

            // The same with an ATR stop of a different width: the loss is still 50.
            var atr = Enumerable.Repeat(3 * Pip, 3).ToArray();
            var a = Simulate(new ExecutionConfig { StopAtr = 2, RiskPerTrade = 50 }, candles, new[] { 1, 1, 1 }, atr: atr).Single();
            Assert.AreEqual(-50.0, a.Pnl, 1e-9);
            Assert.ThrowsExactly<ArgumentException>(() => new FillSimulator(new ExecutionConfig { RiskPerTrade = 50 }, Pip, new List<Trade>()));
        }

        // ---- fill realism ---------------------------------------------------

        [TestMethod]
        public void GapFills_ACandleOpeningBeyondTheStopFillsAtTheOpen()
        {
            // Long from 1.10005 with a 5 pip stop at 1.09955; candle 2 opens 20 pips lower.
            var gapped = new Candle(1.0985, 1.0975, 1.0980) { OpenAt = 1.0980 };
            var candles = new[] { Candle.Flat(1.1000), Candle.Flat(1.1000), gapped };
            var atLevel = Simulate(new ExecutionConfig { StopPips = 5 }, candles, new[] { 1, 1, 1 }).Single();
            Assert.AreEqual(candles[1].Ask - 5 * Pip, atLevel.ExitPrice);

            var atOpen = Simulate(new ExecutionConfig { StopPips = 5, GapFills = true }, candles, new[] { 1, 1, 1 }).Single();
            Assert.AreEqual(ExitReason.Stop, atOpen.Reason);
            Assert.AreEqual(1.0980, atOpen.ExitPrice);
            Assert.IsLessThan(atLevel.Pips, atOpen.Pips, "a gap through the stop costs more than the stop distance");
        }

        [TestMethod]
        public void GapFills_ACandleOpeningBeyondTheTargetFillsAtTheBetterOpen_AndShortsMirror()
        {
            var up = new Candle(1.1032, 1.1028, 1.1030) { OpenAt = 1.1030 };
            var longTrade = Simulate(new ExecutionConfig { TargetPips = 10, GapFills = true },
                new[] { Candle.Flat(1.1000), Candle.Flat(1.1000), up }, new[] { 1, 1, 1 }).Single();
            Assert.AreEqual(ExitReason.Target, longTrade.Reason);
            Assert.AreEqual(1.1030, longTrade.ExitPrice);

            var shortTrade = Simulate(new ExecutionConfig { StopPips = 5, GapFills = true },
                new[] { Candle.Flat(1.1000), Candle.Flat(1.1000), up }, new[] { -1, -1, -1 }).Single();
            Assert.AreEqual(ExitReason.Stop, shortTrade.Reason);
            Assert.AreEqual(1.1030, shortTrade.ExitPrice);
        }

        [TestMethod]
        public void GapFills_TheOpenIsTestedAgainstTheTrailLeftByEarlierCandles()
        {
            // Candle 2 lifts the best price to 1.1020 (trail 1.1014). Candle 3 opens at 1.1016, above
            // that trail, makes a new high of 1.1040 and falls to 1.1030: the trail (now 1.1034) is hit
            // inside the candle, not at its open.
            var candles = new[]
            {
                Candle.Flat(1.1000), Candle.Flat(1.1000),
                new Candle(1.1020, 1.1016, 1.1018),
                new Candle(1.1040, 1.1030, 1.1035) { OpenAt = 1.1016 },
            };
            var t = Simulate(new ExecutionConfig { TrailPips = 6, GapFills = true }, candles, new[] { 1, 1, 1, 1 }).Single();
            Assert.AreEqual(ExitReason.Trail, t.Reason);
            Assert.AreEqual(1.1040 - 6 * Pip, t.ExitPrice);
        }

        [TestMethod]
        public void QuoteSideExits_ALongsStopIsTestedOnTheBid()
        {
            // Stop at 1.09955. The mid low of 1.0996 does not reach it; the bid low (half a pip lower) does.
            var candles = new[] { Candle.Flat(1.1000), Candle.Flat(1.1000), new Candle(1.1001, 1.0996, 1.0999), Candle.Flat(1.0999) };
            var mid = Simulate(new ExecutionConfig { StopPips = 5 }, candles, new[] { 1, 1, 1, 1 }).Single();
            Assert.AreEqual(ExitReason.EndOfRun, mid.Reason);
            var bid = Simulate(new ExecutionConfig { StopPips = 5, QuoteSideExits = true }, candles, new[] { 1, 1, 1, 1 }).Single();
            Assert.AreEqual(ExitReason.Stop, bid.Reason);
            Assert.AreEqual(120L, bid.ExitTime);
        }

        [TestMethod]
        public void QuoteSideExits_ALongsTargetNeedsTheBidToReachIt_AndShortsUseTheAsk()
        {
            // Long target at 1.10105: the mid high 1.1011 reaches it, the bid high 1.10105 - 0.5 pip does not.
            var up = new[] { Candle.Flat(1.1000), Candle.Flat(1.1000), new Candle(1.1011, 1.1000, 1.1005), Candle.Flat(1.1005) };
            Assert.AreEqual(ExitReason.Target, Simulate(new ExecutionConfig { TargetPips = 10 }, up, new[] { 1, 1, 1, 1 }).Single().Reason);
            Assert.AreEqual(ExitReason.EndOfRun,
                Simulate(new ExecutionConfig { TargetPips = 10, QuoteSideExits = true }, up, new[] { 1, 1, 1, 1 }).Single().Reason);

            // Short from 1.09995 with a 5 pip stop at 1.10045: mid high 1.1004 misses, ask high 1.10045 touches.
            var shorts = new[] { Candle.Flat(1.1000), Candle.Flat(1.1000), new Candle(1.1004, 1.0999, 1.1001), Candle.Flat(1.1001) };
            Assert.AreEqual(ExitReason.EndOfRun, Simulate(new ExecutionConfig { StopPips = 5 }, shorts, new[] { -1, -1, -1, -1 }).Single().Reason);
            Assert.AreEqual(ExitReason.Stop,
                Simulate(new ExecutionConfig { StopPips = 5, QuoteSideExits = true }, shorts, new[] { -1, -1, -1, -1 }).Single().Reason);
        }

        [TestMethod]
        public void NoEntryBeforeGap_DropsTheEntryThatWouldBeCarriedAcrossIt()
        {
            var config = new ExecutionConfig { FlatGapHours = 6, NoEntryBeforeGap = true };
            var trades = Simulate(config, Flats(5), new[] { 1, 1, 1, 1, 1 }, gapAfter: i => i == 1);
            var t = trades.Single();
            Assert.AreEqual(180L, t.EntryTime, "dropped on candle 1 and at the gap, decided again on candle 2, filled on candle 3");
        }

        [TestMethod]
        public void EntryHours_OnlyCandlesOpeningInsideTheWindowFillAnEntry()
        {
            // One candle per hour from 00:00. Window [2, 4): the entry decided at 00:00 is dropped at
            // 01:00 and fills at 02:00.
            var config = new ExecutionConfig { EntryHours = (2, 4) };
            var t = Simulate(config, Flats(6), new[] { 1, 1, 1, 1, 1, 1 }, secondsPerCandle: 3600).Single();
            Assert.AreEqual(2 * 3600L, t.EntryTime);

            // Window [23, 1) wraps midnight: hour 0 is inside, hour 1 is not.
            var wrap = new ExecutionConfig { EntryHours = (23, 1) };
            var all = Simulate(wrap, Flats(4), new[] { 0, 1, 1, 0 }, secondsPerCandle: 3600);
            Assert.IsEmpty(all, "decided at 01:00 and 02:00, both outside the window when they would fill");
            var first = Simulate(wrap, Flats(26), Enumerable.Repeat(1, 26).ToArray(), secondsPerCandle: 3600).Single();
            Assert.AreEqual(23 * 3600L, first.EntryTime);
        }
    }
}
