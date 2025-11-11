using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using DataTransfterObjects;
using Trader.Models.OpenAi;

namespace Trader.OpenAi {
    /// <summary>
    /// Builds a compact per-symbol feature snapshot JSON object expected by AI.GetBuysAsync().
    /// Output shape (minified):
    /// {
    ///   "SYM": {
    ///     "ret_1_bp": int, "ret_3_bp": int, "ret_5_bp": int, "ret_10_bp": int,
    ///     "ema3_gt_ema5": 0|1, "ema5_gt_ema8": 0|1, "ema8_gt_ema20": 0|1,
    ///     "dist_hh20_bp": int, "dist_ll20_bp": int,
    ///     "vol_z50": double, "body_ratio": double,
    ///     "new_high_20": 0|1, "new_low_20": 0|1,
    ///     "pos_closes_last5": int, "pos_closes_last10": int,
    ///     "minute": int (0..389), "pm": 0|1
    ///   },
    ///   ...
    /// }
    /// </summary>
    public static class FeatureRequestBuilder {
        public sealed class SymFeat {
            [JsonProperty("ret_1_bp")] public int Ret1Bp { get; set; }
            [JsonProperty("ret_3_bp")] public int Ret3Bp { get; set; }
            [JsonProperty("ret_5_bp")] public int Ret5Bp { get; set; }
            [JsonProperty("ret_10_bp")] public int Ret10Bp { get; set; }

            [JsonProperty("ema3_gt_ema5")] public int Ema3GtEma5 { get; set; }
            [JsonProperty("ema5_gt_ema8")] public int Ema5GtEma8 { get; set; }
            [JsonProperty("ema8_gt_ema20")] public int Ema8GtEma20 { get; set; }

            [JsonProperty("dist_hh20_bp")] public int DistHh20Bp { get; set; }
            [JsonProperty("dist_ll20_bp")] public int DistLl20Bp { get; set; }

            [JsonProperty("vol_z50")] public double VolZ50 { get; set; }
            [JsonProperty("body_ratio")] public double BodyRatio { get; set; }

            [JsonProperty("new_high_20")] public int NewHigh20 { get; set; }
            [JsonProperty("new_low_20")] public int NewLow20 { get; set; }

            [JsonProperty("pos_closes_last5")] public int PosClosesLast5 { get; set; }
            [JsonProperty("pos_closes_last10")] public int PosClosesLast10 { get; set; }

            [JsonProperty("minute")] public int Minute { get; set; } // minutes since midnight, no TZ adjust
            [JsonProperty("pm")] public int Pm { get; set; }     // 0=RTH, 1=pre-market (before 6:30am local)
        }

        /// <param name="candles">Mixed symbols, any order. Uses the most recent bar per symbol as “now”.</param>
        /// <param name="lookback">Bars per symbol to compute rolling features (e.g., 50).</param>
        /// <param name="priceDecimals">Rounding helper (only affects body_ratio division safety).</param>
        /// <param name="minVolWindow">Min bars required to compute z-score; otherwise z=0.</param>
        /// <param name="isPreMarket">Optional PM detector; default: TimeOfDay &lt; 06:30.</param>
        public static string BuildJson(
            IEnumerable<CandlestickTO> candles,
            int lookback = 50,
            int priceDecimals = 4,
            int minVolWindow = 10,
            Func<DateTime, bool> isPreMarket = null) {
            if (candles == null) throw new ArgumentNullException(nameof(candles));
            var isPm = isPreMarket ?? DefaultIsPreMarket;

            // Group by symbol, normalize ascending, take last N, compute features at the last bar.
            var perSym = candles
                .Where(k => !string.IsNullOrWhiteSpace(k.Symbol))
                .GroupBy(k => k.Symbol.ToUpperInvariant())
                .Select(g => NormalizeAscending(g).TakeLast(lookback).ToList())
                .Where(list => list.Count > 0);

            var dict = new Dictionary<string, SymFeat>(StringComparer.OrdinalIgnoreCase);

            foreach (var win in perSym) {
                var n = win.Count;
                if (n == 0) continue;

                // Current (last) bar snapshot
                var last = win[n - 1];

                // Arrays for quick math
                var closes = win.Select(x => x.Closing).ToArray();
                var opens = win.Select(x => x.Opening).ToArray();
                var highs = win.Select(x => x.High).ToArray();
                var lows = win.Select(x => x.Low).ToArray();
                var vols = win.Select(x => x.Volume).ToArray();

                // Returns in bps (guard for insufficient history)
                int ret1 = RetBp(closes, 1);
                int ret3 = RetBp(closes, 3);
                int ret5 = RetBp(closes, 5);
                int ret10 = RetBp(closes, 10);

                // EMAs
                double ema3 = Ema(closes, 3);
                double ema5 = Ema(closes, 5);
                double ema8 = Ema(closes, 8);
                double ema20 = Ema(closes, 20);

                int ema3gt5 = ema3 > ema5 ? 1 : 0;
                int ema5gt8 = ema5 > ema8 ? 1 : 0;
                int ema8gt20 = ema8 > ema20 ? 1 : 0;

                // Rolling extremes (exclude current for “fresh” flags)
                var priorHighs = highs.Take(Math.Max(0, n - 1)).ToArray();
                var priorLows = lows.Take(Math.Max(0, n - 1)).ToArray();
                double hh20 = priorHighs.Length > 0
                    ? priorHighs.TakeLast(Math.Min(20, priorHighs.Length)).Max()
                    : highs.TakeLast(Math.Min(20, highs.Length)).Max();

                double ll20 = priorLows.Length > 0
                    ? priorLows.TakeLast(Math.Min(20, priorLows.Length)).Min()
                    : lows.TakeLast(Math.Min(20, lows.Length)).Min();

                int distHh20Bp = SafeBp(last.Closing, hh20); // close vs 20-bar high
                int distLl20Bp = SafeBp(last.Closing, ll20); // close vs 20-bar low

                int newHigh20 = (last.High >= hh20 && priorHighs.Length > 0) ? 1 : 0;
                int newLow20 = (last.Low <= ll20 && priorLows.Length > 0) ? 1 : 0;

                // Volume z-score over last 50 (or available), using mean/std of the window including current
                double volZ = 0.0;
                var volWin = vols.TakeLast(Math.Min(50, vols.Length)).ToArray();
                if (volWin.Length >= Math.Max(2, minVolWindow)) {
                    double mean = volWin.Average();
                    double sd = StdDev(volWin, mean);
                    volZ = sd > 0 ? (volWin[^1] - mean) / sd : 0.0;
                }

                // Body/Range ratio on last bar
                double body = Math.Abs(last.Closing - last.Opening);
                double range = Math.Max(1e-9, last.High - last.Low); // avoid div-by-zero
                double bodyRatio = Math.Min(10.0, body / range);

                // Recent momentum counts
                int pos5 = PosCloses(closes, 5);
                int pos10 = PosCloses(closes, 10);

                // Minute-of-day & PM (no timezone adjustments as requested)
                int minute = last.DateTimeClose.Hour * 60 + last.DateTimeClose.Minute;
                int pmFlag = isPm(last.DateTimeOpen) ? 1 : 0;

                dict[last.Symbol.ToUpperInvariant()] = new SymFeat {
                    Ret1Bp = ret1,
                    Ret3Bp = ret3,
                    Ret5Bp = ret5,
                    Ret10Bp = ret10,
                    Ema3GtEma5 = ema3gt5,
                    Ema5GtEma8 = ema5gt8,
                    Ema8GtEma20 = ema8gt20,
                    DistHh20Bp = distHh20Bp,
                    DistLl20Bp = distLl20Bp,
                    VolZ50 = Math.Round(volZ, 2),
                    BodyRatio = Math.Round(bodyRatio, 3),
                    NewHigh20 = newHigh20,
                    NewLow20 = newLow20,
                    PosClosesLast5 = pos5,
                    PosClosesLast10 = pos10,
                    Minute = minute,
                    Pm = pmFlag
                };
            }

            var settings = new JsonSerializerSettings {
                NullValueHandling = NullValueHandling.Ignore,
                Formatting = Formatting.None
            };
            return JsonConvert.SerializeObject(dict, settings);
        }

        // ----------------- Helpers -----------------

        private static List<CandlestickTO> NormalizeAscending(IEnumerable<CandlestickTO> raw) {
            // Oldest -> newest; dedupe by DateTimeOpen
            var asc = raw
                .OrderBy(x => x.DateTimeOpen)
                .GroupBy(x => x.DateTimeOpen)
                .Select(g => g.First())
                .ToList();

            for (int i = 1; i < asc.Count; i++)
                if (asc[i].DateTimeOpen <= asc[i - 1].DateTimeOpen)
                    throw new InvalidOperationException("Non-ascending or duplicate candle times detected.");

            return asc;
        }

        private static bool DefaultIsPreMarket(DateTime t) {
            // As you requested earlier: ignore timezones; 06:30 = premarket cutoff
            var cutoff = new TimeSpan(6, 30, 0);
            return t.TimeOfDay < cutoff;
        }

        private static int RetBp(double[] closes, int n) {
            if (closes.Length <= n) return 0;
            var prev = closes[^(n + 1)];
            var curr = closes[^1];
            if (prev == 0) return 0;
            return (int)Math.Round(10000.0 * ((curr - prev) / prev));
        }

        private static int SafeBp(double curr, double refPx) {
            if (refPx == 0) return 0;
            return (int)Math.Round(10000.0 * ((curr / refPx) - 1.0));
        }

        private static double Ema(double[] series, int span) {
            if (series.Length == 0) return 0;
            // Simple init with first value; standard smoothing
            double alpha = 2.0 / (span + 1.0);
            double ema = series[0];
            for (int i = 1; i < series.Length; i++)
                ema += alpha * (series[i] - ema);
            return ema;
            // (You can switch to Wilder/other seeds if you prefer.)
        }

        private static double StdDev(double[] arr, double mean) {
            double sumSq = 0;
            for (int i = 0; i < arr.Length; i++) {
                double d = arr[i] - mean;
                sumSq += d * d;
            }
            return Math.Sqrt(sumSq / Math.Max(1, arr.Length - 1));
        }

        private static int PosCloses(double[] closes, int lastN) {
            int n = Math.Min(lastN, closes.Length - 1);
            if (n <= 0) return 0;
            int cnt = 0;
            for (int i = closes.Length - n; i < closes.Length; i++) {
                // compare c[i] with c[i-1]
                if (i - 1 >= 0 && closes[i] > closes[i - 1]) cnt++;
            }
            return cnt;
        }
    }
}
