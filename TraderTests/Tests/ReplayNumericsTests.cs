using System.Text;
using System.Text.Json;
using Trader.Replay.Data;
using Trader.Replay.Numerics;

namespace TraderTests.Tests
{
    /// <summary>
    /// The streaming numeric primitives against results computed by pandas and
    /// NumPy (TestData/numeric_vectors.json, written by
    /// backtest/make_test_vectors.py). Every comparison is of bit patterns.
    /// </summary>
    [TestClass]
    public class ReplayNumericsTests
    {
        private static JsonElement _vectors;

        [ClassInitialize]
        public static void LoadVectors(TestContext _)
        {
            var path = Path.Combine(RepositoryPaths.Root, "TraderTests", "TestData", "numeric_vectors.json");
            _vectors = JsonDocument.Parse(File.ReadAllText(path)).RootElement;
        }

        private static double FromBits(JsonElement hex) =>
            BitConverter.UInt64BitsToDouble(Convert.ToUInt64(hex.GetString()!, 16));

        private static double[] Doubles(JsonElement array) => array.EnumerateArray().Select(FromBits).ToArray();

        private static void AssertSameBits(double[] expected, double[] actual, string what)
        {
            Assert.HasCount(expected.Length, actual, what);
            for (var i = 0; i < expected.Length; i++)
            {
                if (double.IsNaN(expected[i]) && double.IsNaN(actual[i])) continue;
                if (BitConverter.DoubleToInt64Bits(expected[i]) != BitConverter.DoubleToInt64Bits(actual[i]))
                    Assert.Fail($"{what}[{i}]: expected {expected[i]:R}, got {actual[i]:R}");
            }
        }

        private static void ForEachSeries(string prefix, Func<int, double[], double[]> compute)
        {
            var checkedAny = false;
            foreach (var series in _vectors.GetProperty("series").EnumerateArray())
            {
                var input = Doubles(series.GetProperty("input"));
                foreach (var result in series.GetProperty("results").EnumerateObject())
                {
                    if (!result.Name.StartsWith(prefix, StringComparison.Ordinal)) continue;
                    var parameter = result.Name.Length > prefix.Length ? int.Parse(result.Name[prefix.Length..]) : 0;
                    AssertSameBits(Doubles(result.Value), compute(parameter, input),
                        $"{series.GetProperty("name").GetString()}.{result.Name}");
                    checkedAny = true;
                }
            }
            Assert.IsTrue(checkedAny, $"no vectors named {prefix}*");
        }

        [TestMethod]
        public void Ewm_WithSpan_MatchesPandasBitForBit() =>
            ForEachSeries("ewm_span_", (span, x) => { var e = Ewm.FromSpan(span); return x.Select(v => e.Update(v)).ToArray(); });

        [TestMethod]
        public void Ewm_WithReciprocalAlpha_MatchesPandasBitForBit() =>
            ForEachSeries("ewm_alpha_", (n, x) => { var e = Ewm.FromReciprocalAlpha(n); return x.Select(v => e.Update(v)).ToArray(); });

        [TestMethod]
        public void RollingMean_MatchesPandasBitForBit() =>
            ForEachSeries("mean_", (n, x) => { var m = new RollingMean(n); return x.Select(m.Update).ToArray(); });

        [TestMethod]
        public void RollingStd_MatchesPandasBitForBit() =>
            ForEachSeries("std_", (n, x) => { var v = new RollingVariance(n); return x.Select(v.UpdateStd).ToArray(); });

        [TestMethod]
        public void RollingMax_MatchesPandasBitForBit() =>
            ForEachSeries("max_", (n, x) => { var m = new RollingExtremum(n, true); return x.Select(m.Update).ToArray(); });

        [TestMethod]
        public void RollingMin_MatchesPandasBitForBit() =>
            ForEachSeries("min_", (n, x) => { var m = new RollingExtremum(n, false); return x.Select(m.Update).ToArray(); });

        [TestMethod]
        public void CumulativeSum_MatchesPandasBitForBit() =>
            ForEachSeries("cumsum", (_, x) => { var c = new CumulativeSum(); return x.Select(v => c.Update(v)).ToArray(); });

        [TestMethod]
        public void RollingVariance_RecomputesWhenScaleCollapses()
        {
            // The vectors only prove the recompute path if they actually reach it.
            var series = _vectors.GetProperty("series").EnumerateArray()
                .Single(s => s.GetProperty("name").GetString() == "scale_collapse");
            var variance = new RollingVariance(20);
            foreach (var v in Doubles(series.GetProperty("input"))) variance.Update(v);
            Assert.IsGreaterThan(0, variance.Recomputations);
        }

        [TestMethod]
        public void LedgerRounding_MatchesNumPyIncludingTies()
        {
            foreach (var c in _vectors.GetProperty("rounding").EnumerateArray())
            {
                var value = FromBits(c.GetProperty("value"));
                var digits = c.GetProperty("digits").GetInt32();
                var expected = FromBits(c.GetProperty("rounded"));
                var actual = DecimalRound.Round(value, digits);
                Assert.AreEqual(BitConverter.DoubleToInt64Bits(expected), BitConverter.DoubleToInt64Bits(actual),
                    $"round({value:R}, {digits})");

                var units = DecimalRound.RoundToUnits(value, digits, out var negative);
                var text = (negative ? "-" : "") + (units / Math.Pow(10, digits)).ToString("F" + digits,
                    System.Globalization.CultureInfo.InvariantCulture);
                Assert.AreEqual(c.GetProperty("text").GetString(), text, $"text of round({value:R}, {digits})");
            }
        }

        [TestMethod]
        public void LedgerRounding_IsNotCorrectlyRoundedDecimalRounding()
        {
            // 1.115 is stored as 1.11499999999999999...; rounding its exact value gives 1.11.
            // Multiply-round-divide gives 1.12, and that is the ledger's definition.
            Assert.AreEqual(1.12, DecimalRound.Round(1.115, 2));
            Assert.AreEqual("1.11", 1.115.ToString("F2", System.Globalization.CultureInfo.InvariantCulture));
        }

        [TestMethod]
        public void DecimalParser_IsCorrectlyRounded()
        {
            foreach (var c in _vectors.GetProperty("parsing").EnumerateArray())
            {
                var text = c.GetProperty("text").GetString()!;
                var expected = FromBits(c.GetProperty("value"));
                var actual = DecimalParser.Parse(Encoding.ASCII.GetBytes(text));
                Assert.AreEqual(BitConverter.DoubleToInt64Bits(expected), BitConverter.DoubleToInt64Bits(actual), text);
            }
        }

        [TestMethod]
        public void DecimalParser_RejectsGarbage()
        {
            Assert.ThrowsExactly<FormatException>(() => DecimalParser.Parse(Encoding.ASCII.GetBytes("1.2.3")));
            Assert.ThrowsExactly<FormatException>(() => DecimalParser.Parse(Encoding.ASCII.GetBytes("")));
            Assert.ThrowsExactly<FormatException>(() => DecimalParser.Parse(Encoding.ASCII.GetBytes("abc")));
        }

        [TestMethod]
        public void Timestamp_RoundTripsAndRejectsSubSeconds()
        {
            var t = Timestamp.Parse(Encoding.ASCII.GetBytes("2026-05-08 20:23:00.000"));
            Assert.AreEqual(new DateTimeOffset(2026, 5, 8, 20, 23, 0, TimeSpan.Zero).ToUnixTimeSeconds(), t);
            Assert.AreEqual("2026-05-08T20:23:00", Timestamp.ToText(t));
            Assert.AreEqual("2026-05-08", Timestamp.DateString(t));
            Assert.AreEqual("1969-12-31T23:59:59", Timestamp.ToText(-1));
            Assert.AreEqual("2024-02-29T00:00:00", Timestamp.ToText(Timestamp.Parse(Encoding.ASCII.GetBytes("2024-02-29T00:00:00"))));
            Assert.ThrowsExactly<FormatException>(() => Timestamp.Parse(Encoding.ASCII.GetBytes("2026-05-08 20:23:00.500")));
            Assert.ThrowsExactly<FormatException>(() => Timestamp.Parse(Encoding.ASCII.GetBytes("2026-02-30 00:00:00")));
        }

        [TestMethod]
        public void Resampler_AlignsBinsToMidnightAndDropsEmptyOnes()
        {
            long T(string s) => Timestamp.Parse(Encoding.ASCII.GetBytes(s));
            var time = new[] { T("2026-05-08 20:23:00"), T("2026-05-08 20:24:00"), T("2026-05-08 20:25:00"), T("2026-05-08 20:41:00") };
            var bars = new Bars(time,
                open: new[] { 1.0, 2.0, 3.0, 4.0 }, high: new[] { 1.5, 2.5, 3.5, 4.5 }, low: new[] { 0.5, 0.2, 2.5, 3.5 },
                close: new[] { 1.1, 2.1, 3.1, 4.1 }, volume: new[] { 10.0, 20.0, 30.0, 40.0 },
                bid: new[] { 1.0, 2.0, 3.0, 4.0 }, ask: new[] { 1.2, 2.2, 3.2, 4.2 });

            var r = Resampler.Resample(bars, 5);

            // 20:20-20:25 holds two candles, 20:25-20:30 one, 20:30-20:40 none, 20:40-20:45 one.
            CollectionAssert.AreEqual(new[] { T("2026-05-08 20:20:00"), T("2026-05-08 20:25:00"), T("2026-05-08 20:40:00") }, r.Time);
            CollectionAssert.AreEqual(new[] { 1.0, 3.0, 4.0 }, r.Open);
            CollectionAssert.AreEqual(new[] { 2.5, 3.5, 4.5 }, r.High);
            CollectionAssert.AreEqual(new[] { 0.2, 2.5, 3.5 }, r.Low);
            CollectionAssert.AreEqual(new[] { 2.1, 3.1, 4.1 }, r.Close);
            CollectionAssert.AreEqual(new[] { 30.0, 30.0, 40.0 }, r.Volume);
            CollectionAssert.AreEqual(new[] { 2.2, 3.2, 4.2 }, r.Ask);
            Assert.AreSame(bars, Resampler.Resample(bars, 1));
        }
    }

    internal static class RepositoryPaths
    {
        /// <summary>The repository root: the nearest folder above the test binaries that holds backtest/.</summary>
        public static string Root { get; } = Find();

        private static string Find()
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
                if (Directory.Exists(Path.Combine(dir.FullName, "backtest")) &&
                    Directory.Exists(Path.Combine(dir.FullName, "ReplayEngine")))
                    return dir.FullName;
            throw new DirectoryNotFoundException("Cannot find the repository root above " + AppContext.BaseDirectory);
        }
    }
}
