using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Trader.Replay;
using Trader.Replay.Data;
using Trader.Replay.Indicators;
using Trader.Replay.Strategies;

namespace TraderTests.Tests
{
    /// <summary>
    /// The engine end to end: loading, determinism, ledgers, and the full
    /// dataset against the digests recorded from the reference backtester.
    /// </summary>
    [TestClass]
    public class ReplayEngineTests
    {
        private static string _folder = "";

        private static readonly RunConfig[] Configs =
        {
            new() { Name = "stops", StopPips = 3, TargetPips = 4, TrailPips = 2, StrategySet = "all" },
            new() { Name = "hourly", Mode = "continuous", Timeframe = 5, StrategySet = "sweep", StopPips = 8, FlatGapHours = 6 },
        };

        [ClassInitialize]
        public static void WriteCandles(TestContext _)
        {
            _folder = Path.Combine(Path.GetTempPath(), $"replay-test-{Guid.NewGuid():N}");
            Directory.CreateDirectory(_folder);
            long rowId = 1;
            foreach (var (symbol, start) in new[] { ("EUR_USD", 1.17), ("USD_JPY", 159.2) })
            {
                var random = new Random(symbol.Length * 7919 + symbol[0]);
                var price = start;
                foreach (var day in new[] { new DateTime(2026, 7, 2), new DateTime(2026, 7, 3), new DateTime(2026, 7, 6) })
                {
                    var text = new StringBuilder("RowId,Exchange,Symbol,DateTimeOpen,DateTimeClose,Opening,Closing,Low,High,Volume,Bid,Ask\n");
                    for (var minute = 0; minute < 600; minute++)
                    {
                        var open = price;
                        var step = symbol.EndsWith("JPY") ? 0.01 : 0.0001;
                        price = Math.Round(price + (random.NextDouble() - 0.5) * 6 * step, 6);
                        var high = Math.Round(Math.Max(open, price) + random.NextDouble() * 2 * step, 6);
                        var low = Math.Round(Math.Min(open, price) - random.NextDouble() * 2 * step, 6);
                        var t = day.AddMinutes(minute);
                        text.Append(FormattableString.Invariant(
                            $"{rowId++},Test,{symbol},{t:yyyy-MM-dd HH:mm:ss}.000,{t.AddMinutes(1):yyyy-MM-dd HH:mm:ss}.000,{open:F6},{price:F6},{low:F6},{high:F6},{random.Next(1, 90)}.000000,{price - 0.7 * step:F6},{price + 0.7 * step:F6}\n"));
                    }
                    File.WriteAllText(Path.Combine(_folder, $"candles_{day:yyyy-MM-dd}_{symbol}.csv"), text.ToString());
                }
            }
        }

        [ClassCleanup]
        public static void DeleteCandles() => Directory.Delete(_folder, true);

        private static string[] Digests(ReplayReport report) =>
            report.Configs.SelectMany(c => c.Symbols.Select(s => $"{c.Config.Name}/{s.Symbol}/{s.Trades}/{s.Digest}")).ToArray();

        [TestMethod]
        public void Load_GroupsCandlesIntoPairsAndSessions()
        {
            var data = DataSet.Load(_folder);
            CollectionAssert.AreEqual(new[] { "EUR_USD", "USD_JPY" }, data.Symbols.ToArray());
            CollectionAssert.AreEqual(new[] { "2026-07-02", "2026-07-03", "2026-07-06" }, data.Sessions.ToArray());
            Assert.AreEqual(3600, data.BarCount);
            Assert.AreEqual(1800, data.Continuous("EUR_USD").Count);
            Assert.AreEqual(600, data.SessionsOf("USD_JPY")[1].Bars.Count);
            Assert.HasCount(1, DataSet.Load(_folder, day: "2026-07-03").Sessions);
        }

        [TestMethod]
        public void Replay_IsIdenticalForAnyThreadCountAndFileOrder()
        {
            var files = DataSet.ResolveFiles(_folder);
            var baseline = Digests(ReplayRunner.Run(DataSet.Load(files, threads: 1), Configs, new ReplayOptions { Threads = 1 }));
            var threaded = Digests(ReplayRunner.Run(DataSet.Load(files, threads: 8), Configs, new ReplayOptions { Threads = 8 }));
            var reversed = Digests(ReplayRunner.Run(DataSet.Load(files.Reverse()), Configs));
            CollectionAssert.AreEqual(baseline, threaded);
            CollectionAssert.AreEqual(baseline, reversed);
            Assert.AreEqual(DataSet.Load(files).Fingerprint, DataSet.Load(files.Reverse()).Fingerprint);
        }

        [TestMethod]
        public void Replay_ProducesTradesFromEveryConfiguration_AndSharedPassesDoNotInterfere()
        {
            var data = DataSet.Load(_folder);
            var together = ReplayRunner.Run(data, Configs);
            foreach (var c in together.Configs) Assert.IsGreaterThan(0, c.Trades, c.Config.Name);

            // A configuration replayed alone gives the same ledger as when it shares a pass with others.
            var sameCandles = new[] { Configs[0], Configs[0] with { Name = "other", StopPips = 9, TrailPips = null } };
            var shared = ReplayRunner.Run(data, sameCandles);
            var alone = ReplayRunner.Run(data, new[] { Configs[0] });
            Assert.AreEqual(alone.Configs[0].Fingerprint, shared.Configs[0].Fingerprint);
            Assert.AreNotEqual(shared.Configs[0].Fingerprint, shared.Configs[1].Fingerprint);
        }

        [TestMethod]
        public void LedgerFiles_HashToTheReportedDigests_AndCarryExactValues()
        {
            var ledgers = Path.Combine(_folder, "ledgers");
            var report = ReplayRunner.Run(DataSet.Load(_folder), Configs, new ReplayOptions { LedgerDirectory = ledgers });
            foreach (var c in report.Configs)
            {
                foreach (var s in c.Symbols)
                {
                    var bytes = File.ReadAllBytes(Path.Combine(ledgers, c.Config.Name, s.Symbol + ".csv"));
                    Assert.AreEqual(s.Digest, Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant());
                    var lines = Encoding.ASCII.GetString(bytes).Split('\n', StringSplitOptions.RemoveEmptyEntries);
                    Assert.AreEqual(LedgerWriter.Header.TrimEnd('\n'), lines[0]);
                    Assert.HasCount((int)s.Trades + 1, lines);
                    foreach (var line in lines.Skip(1))
                    {
                        var f = line.Split(',');
                        Assert.HasCount(16, f);
                        // The printed numbers are the ledger rounding of the exact ones carried as bits.
                        double Exact(int i) => BitConverter.UInt64BitsToDouble(Convert.ToUInt64(f[i], 16));
                        var inv = System.Globalization.CultureInfo.InvariantCulture;
                        Assert.AreEqual(double.Parse(f[5], inv), Math.Round(Exact(12) * 1e6) / 1e6);
                        Assert.AreEqual(double.Parse(f[7], inv), Math.Round(Exact(13) * 1e6) / 1e6);
                        Assert.AreEqual(double.Parse(f[8], inv), Math.Round(Exact(14) * 1e2) / 1e2);
                        Assert.AreEqual(double.Parse(f[9], inv), Math.Round(Exact(15) * 1e4) / 1e4);
                    }
                }
                Assert.AreEqual(c.Fingerprint, ReplayRunner.CombineDigests(c.Symbols.Select(s => s.Digest)));
            }
            Directory.Delete(ledgers, true);
        }

        [TestMethod]
        public void Load_RefusesCandlesWhoseOrderIsAmbiguous()
        {
            var folder = Path.Combine(_folder, "ambiguous");
            Directory.CreateDirectory(folder);
            const string header = "Symbol,DateTimeOpen,Opening,Closing,Low,High,Volume,Bid,Ask\n";
            const string row = "EUR_USD,2026-07-02 00:00:00,1.1,1.1,1.1,1.1,5,1.1,1.1\n";
            File.WriteAllText(Path.Combine(folder, "a.csv"), header + row + row);
            var error = Assert.ThrowsExactly<FormatException>(() => DataSet.Load(folder));
            StringAssert.Contains(error.Message, "ambiguous");
            Directory.Delete(folder, true);
        }

        [TestMethod]
        public void Load_TakesACandlePresentInTwoFilesOnce_AndReportsWhereAFileIsBroken()
        {
            var folder = Path.Combine(_folder, "overlap");
            Directory.CreateDirectory(folder);
            const string header = "RowId,Symbol,DateTimeOpen,Opening,Closing,Low,High,Volume,Bid,Ask\n";
            File.WriteAllText(Path.Combine(folder, "a.csv"), header + "1,EUR_USD,2026-07-02 00:00:00,1.1,1.1,1.1,1.1,5,1.1,1.1\n");
            File.WriteAllText(Path.Combine(folder, "b.csv"), header
                + "1,EUR_USD,2026-07-02 00:00:00,1.1,1.1,1.1,1.1,5,1.1,1.1\n"
                + "2,EUR_USD,2026-07-02 00:01:00,1.1,1.1,1.1,1.1,5,1.1,1.1\n");
            Assert.AreEqual(2, DataSet.Load(folder).BarCount);

            File.WriteAllText(Path.Combine(folder, "c.csv"), header + "3,EUR_USD,2026-07-02 00:02:00,1.1,oops,1.1,1.1,5,1.1,1.1\n");
            var error = Assert.ThrowsExactly<FormatException>(() => DataSet.Load(folder));
            StringAssert.Contains(error.Message, "c.csv");
            StringAssert.Contains(error.Message, "line 2");
            Directory.Delete(folder, true);
        }

        [TestMethod]
        public void Catalog_HasTheBacktestersStrategies_EachNamedOnce()
        {
            Assert.HasCount(15, StrategyCatalog.Simple);
            Assert.HasCount(15, StrategyCatalog.Confluence);
            Assert.HasCount(30, StrategyCatalog.All);
            Assert.HasCount(71, StrategyCatalog.Sweep);
            foreach (var set in StrategyCatalog.SetNames)
            {
                var names = StrategyCatalog.Set(set).Select(d => d.Name).ToArray();
                Assert.HasCount(names.Length, names.Distinct().ToArray(), set);
            }
            Assert.IsTrue(StrategyCatalog.Sweep.Any(d => d.Name == "bbbreak_20_2.5"), "the strategy of strategy_spec.md");
        }

        [TestMethod]
        public void IndicatorGraph_ComputesASharedSeriesOnce()
        {
            var graph = new IndicatorGraph();
            foreach (var definition in StrategyCatalog.All) definition.Build(graph);
            var afterAll = graph.NodeCount;
            Assert.AreSame(graph.Ema(9), graph.Ema(graph.Close, 9));
            Assert.AreSame(graph.Atr(14), graph.Wilder(graph.TrueRange(), 14));
            foreach (var definition in StrategyCatalog.All) definition.Build(graph);
            Assert.AreEqual(afterAll, graph.NodeCount, "building the same strategies again adds no indicators");
            Assert.AreEqual(graph.Nodes.Count, graph.Nodes.Select(n => n.Name).Distinct().Count());
        }

        /// <summary>
        /// The checkable bar. Replays every configuration of
        /// backtest/parity_matrix.json over backtest/data_1min_long and requires
        /// every pair's ledger digest to equal the one the pandas reference
        /// produced (backtest/parity_golden.json): zero mismatched trades.
        /// </summary>
        [TestMethod]
        [TestCategory("FullDataset")]
        public void FullDataset_EveryLedgerMatchesTheReferenceBacktester()
        {
            var backtest = Path.Combine(RepositoryPaths.Root, "backtest");
            var folder = Path.Combine(backtest, "data_1min_long");
            var goldenPath = Path.Combine(backtest, "parity_golden.json");
            if (!Directory.Exists(folder) || !File.Exists(goldenPath))
                Assert.Inconclusive("backtest/data_1min_long or backtest/parity_golden.json is not present.");

            AssertMatchesGolden(folder, goldenPath);
        }

        /// <summary>
        /// The same bar on data that needs no recorded candles: the engine
        /// writes its synthetic dataset (identical bytes on every machine) and
        /// every ledger must equal the digest the pandas reference produced
        /// for it (backtest/parity_golden_synthetic.json).
        /// </summary>
        [TestMethod]
        public void SyntheticDataset_EveryLedgerMatchesTheReferenceBacktester()
        {
            var folder = Path.Combine(Path.GetTempPath(), "replay-synthetic-test-" + Guid.NewGuid().ToString("N"));
            try
            {
                SyntheticData.Write(folder);
                AssertMatchesGolden(folder, Path.Combine(RepositoryPaths.Root, "backtest", "parity_golden_synthetic.json"));
            }
            finally
            {
                if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
            }
        }

        private static void AssertMatchesGolden(string folder, string goldenPath)
        {
            var backtest = Path.Combine(RepositoryPaths.Root, "backtest");
            using var golden = JsonDocument.Parse(File.ReadAllText(goldenPath));
            var data = DataSet.Load(folder);
            Assert.AreEqual(golden.RootElement.GetProperty("dataset").GetProperty("fingerprint").GetString(), data.Fingerprint,
                "the golden digests were recorded for different data");

            var matrix = RunMatrix.Load(Path.Combine(backtest, "parity_matrix.json"));
            var report = ReplayRunner.Run(data, matrix.Configs);

            var expected = golden.RootElement.GetProperty("configs");
            Assert.HasCount(expected.EnumerateObject().Count(), report.Configs);
            long trades = 0;
            var mismatched = new List<string>();
            foreach (var c in report.Configs)
            {
                var e = expected.GetProperty(c.Config.Name);
                foreach (var s in c.Symbols)
                {
                    var es = e.GetProperty("symbols").GetProperty(s.Symbol);
                    if (es.GetProperty("digest").GetString() != s.Digest || es.GetProperty("trades").GetInt64() != s.Trades)
                        mismatched.Add($"{c.Config.Name}/{s.Symbol}");
                }
                Assert.AreEqual(e.GetProperty("fingerprint").GetString(), c.Fingerprint, c.Config.Name);
                trades += c.Trades;
            }
            Assert.IsEmpty(mismatched, "pair ledgers that differ from the reference: " + string.Join(", ", mismatched));
            Assert.AreEqual(golden.RootElement.GetProperty("trades").GetInt64(), trades);
        }
    }
}
