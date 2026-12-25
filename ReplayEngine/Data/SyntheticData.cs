using System.Globalization;
using System.Text;

namespace Trader.Replay.Data;

/// <summary>
/// Writes a synthetic candle dataset in the recorded files' format.
///
/// It exists so the parity bar can be checked where the recorded candles are
/// not available: the same files are produced on every machine, the pandas
/// reference is run on them once, and its ledger digests are kept in
/// backtest/parity_golden_synthetic.json.
///
/// Everything is integer arithmetic on a fixed generator (SplitMix64), and
/// prices are written as exact six-decimal text, so the bytes do not depend on
/// the platform, the culture or the floating-point unit. Changing anything
/// here changes the dataset fingerprint, and the golden file must then be
/// rewritten with <c>parity.py --write-golden</c>.
///
/// The prices are a random walk. They say nothing about any market.
/// </summary>
public static class SyntheticData
{
    public const int DefaultSessions = 78;
    public const ulong DefaultSeed = 20260508;

    /// <summary>One price tick, in millionths; 20 ticks make a pip for every pair.</summary>
    private readonly record struct Pair(string Symbol, long TickMillionths, long StartTicks, int Volatility, int HalfSpreadTicks);

    private static readonly Pair[] Pairs =
    {
        new("AUD_USD", 5, 144_958, 9, 16),
        new("EUR_JPY", 500, 368_400, 14, 22),
        new("EUR_USD", 5, 235_347, 10, 15),
        new("GBP_JPY", 500, 421_800, 18, 34),
        new("GBP_USD", 5, 269_120, 12, 20),
        new("NZD_USD", 5, 119_500, 8, 18),
        new("USD_CAD", 5, 273_860, 9, 19),
        new("USD_CHF", 5, 159_240, 9, 18),
        new("USD_JPY", 500, 313_406, 13, 18),
        new("USD_MXN", 5, 3_443_519, 90, 640),
    };

    /// <summary>Activity by hour of day (UTC), in eighths.</summary>
    private static readonly int[] HourFactor =
    {
        5, 5, 5, 4, 4, 5, 6, 9, 11, 10, 9, 8, 10, 13, 14, 12, 10, 8, 7, 6, 5, 4, 4, 4,
    };

    /// <summary>
    /// Write <paramref name="sessions"/> session files for each of the ten
    /// pairs into <paramref name="folder"/>, which must be empty or absent.
    /// Returns the number of candles written.
    /// </summary>
    public static long Write(string folder, int sessions = DefaultSessions, ulong seed = DefaultSeed)
    {
        if (sessions < 1) throw new ArgumentException("the number of sessions must be at least 1");
        if (Directory.Exists(folder) && Directory.EnumerateFileSystemEntries(folder).Any())
            throw new IOException($"'{folder}' is not empty; synthetic data is only written to an empty folder");
        Directory.CreateDirectory(folder);

        var days = SessionDays(sessions);
        var counts = new long[Pairs.Length];
        Parallel.For(0, Pairs.Length, p => counts[p] = WritePair(folder, Pairs[p], p, days, seed));
        return counts.Sum();
    }

    /// <summary>Sunday evening to Friday evening, starting Friday 2026-05-08; no Saturdays.</summary>
    private static List<DateTime> SessionDays(int sessions)
    {
        var days = new List<DateTime>(sessions);
        for (var day = new DateTime(2026, 5, 8, 0, 0, 0, DateTimeKind.Utc); days.Count < sessions; day = day.AddDays(1))
            if (day.DayOfWeek != DayOfWeek.Saturday) days.Add(day);
        return days;
    }

    private static long WritePair(string folder, Pair pair, int pairIndex, List<DateTime> days, ulong seed)
    {
        var random = new SplitMix64(seed * 1_000_003UL + (ulong)pairIndex);
        var close = pair.StartTicks;
        var regime = 8;                                   // volatility regime, in eighths
        long rowId = pairIndex * 10_000_000L;
        long written = 0;
        var text = new StringBuilder(160 * 1440);

        foreach (var day in days)
        {
            // The market opens Sunday 21:00 and closes Friday 21:00 (UTC).
            var first = day.DayOfWeek == DayOfWeek.Sunday ? 21 * 60 : 0;
            var last = day.DayOfWeek == DayOfWeek.Friday ? 21 * 60 : 24 * 60;

            text.Clear();
            text.Append("RowId,DateTimeInsert,Exchange,Symbol,DateTimeOpen,DateTimeClose,Opening,Closing,Low,High,Volume,Bid,Ask,NumberOfTrades,TakerBuyBaseAssetVolume\n");
            var sessionStart = true;
            for (var minute = first; minute < last; minute++)
            {
                if (random.Below(20) == 0) continue;      // a minute with no quotes

                if (random.Below(64) == 0) regime = Math.Clamp(regime + (int)random.Below(5) - 2, 4, 24);
                var v = Math.Max(1, pair.Volatility * HourFactor[minute / 60] * regime / 64);

                var gap = sessionStart ? 6 * v : 2;
                var open = close + random.Between(-gap, gap);
                sessionStart = false;

                long step = 0;
                for (var i = 0; i < 4; i++) step += random.Between(-v, v);
                step /= 2;
                if (random.Below(3000) == 0)              // a news-like jump of 10 to 60 pips
                    step += (random.Below(2) == 0 ? 1 : -1) * random.Between(200, 1200);
                step -= (open - pair.StartTicks) / 8192;  // a weak pull back towards the start

                close = open + step;
                var high = Math.Max(open, close) + random.Between(0, v);
                var low = Math.Min(open, close) - random.Between(0, v);

                long half = pair.HalfSpreadTicks + random.Between(0, pair.HalfSpreadTicks / 4);
                if (random.Below(40) == 0) half *= random.Between(2, 5);   // a moment of thin liquidity
                var volume = 1 + random.Between(0, 21) * random.Between(0, 21);

                var opened = day.AddMinutes(minute);
                text.Append(++rowId).Append(",2026-08-06 20:23:59.000,Oanda,").Append(pair.Symbol).Append(',');
                AppendTime(text, opened).Append(',');
                AppendTime(text, opened.AddMinutes(1)).Append(',');
                AppendPrice(text, open * pair.TickMillionths).Append(',');
                AppendPrice(text, close * pair.TickMillionths).Append(',');
                AppendPrice(text, low * pair.TickMillionths).Append(',');
                AppendPrice(text, high * pair.TickMillionths).Append(',');
                text.Append(volume).Append(".000000,");
                AppendPrice(text, (close - half) * pair.TickMillionths).Append(',');
                AppendPrice(text, (close + half) * pair.TickMillionths).Append(",0,0\n");
                written++;
            }

            var name = $"candles_{day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)}_{pair.Symbol}.csv";
            File.WriteAllText(Path.Combine(folder, name), text.ToString(), new UTF8Encoding(false));
        }
        return written;
    }

    private static StringBuilder AppendTime(StringBuilder text, DateTime time) =>
        text.Append(time.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)).Append(".000");

    private static StringBuilder AppendPrice(StringBuilder text, long millionths)
    {
        if (millionths <= 0) throw new InvalidOperationException("synthetic price fell to zero");
        return text.Append(millionths / 1_000_000).Append('.')
            .Append((millionths % 1_000_000).ToString("D6", CultureInfo.InvariantCulture));
    }

    /// <summary>SplitMix64 (Steele, Lea and Flood): fixed, portable, and enough for test data.</summary>
    private struct SplitMix64
    {
        private ulong _state;

        public SplitMix64(ulong seed) => _state = seed;

        private ulong Next()
        {
            var z = _state += 0x9E3779B97F4A7C15UL;
            z = (z ^ (z >> 30)) * 0xBF58476D1CE4E5B9UL;
            z = (z ^ (z >> 27)) * 0x94D049BB133111EBUL;
            return z ^ (z >> 31);
        }

        /// <summary>A value in [0, n). The slight modulo bias is irrelevant here and part of the definition.</summary>
        public long Below(long n) => (long)(Next() % (ulong)n);

        /// <summary>A value in [low, high], both ends included.</summary>
        public long Between(long low, long high) => low + Below(high - low + 1);
    }
}
