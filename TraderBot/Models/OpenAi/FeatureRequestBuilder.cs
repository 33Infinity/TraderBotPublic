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
            // Returns in basis points
            [JsonProperty("ret_1_bp")] public int Ret1Bp { get; set; }
            [JsonProperty("ret_3_bp")] public int Ret3Bp { get; set; }
            [JsonProperty("ret_5_bp")] public int Ret5Bp { get; set; }
            [JsonProperty("ret_10_bp")] public int Ret10Bp { get; set; }

            // EMA relationships
            [JsonProperty("ema3_gt_ema5")] public int Ema3GtEma5 { get; set; }
            [JsonProperty("ema5_gt_ema8")] public int Ema5GtEma8 { get; set; }
            [JsonProperty("ema8_gt_ema20")] public int Ema8GtEma20 { get; set; }

            // Distance to recent extremes
            [JsonProperty("dist_hh20_bp")] public int DistHh20Bp { get; set; }
            [JsonProperty("dist_ll20_bp")] public int DistLl20Bp { get; set; }

            // Volume and volatility
            [JsonProperty("vol_z50")] public double VolZ50 { get; set; }
            [JsonProperty("body_ratio")] public double BodyRatio { get; set; }
            [JsonProperty("atr_14_bp")] public int Atr14Bp { get; set; } // Average True Range in bps

            // Extremes
            [JsonProperty("new_high_20")] public int NewHigh20 { get; set; }
            [JsonProperty("new_low_20")] public int NewLow20 { get; set; }

            // Momentum counts
            [JsonProperty("pos_closes_last5")] public int PosClosesLast5 { get; set; }
            [JsonProperty("pos_closes_last10")] public int PosClosesLast10 { get; set; }

            // Technical oscillators
            [JsonProperty("rsi_14")] public double Rsi14 { get; set; }
            [JsonProperty("macd_signal")] public double MacdSignal { get; set; } // MACD line - Signal line
            [JsonProperty("bb_position")] public double BbPosition { get; set; } // Position within Bollinger Bands (0-1)

            // Support/Resistance
            [JsonProperty("near_support_bp")] public int NearSupportBp { get; set; } // Distance to nearest support
            [JsonProperty("near_resistance_bp")] public int NearResistanceBp { get; set; } // Distance to nearest resistance

            // Time context
            [JsonProperty("minute")] public int Minute { get; set; } // minutes since midnight, no TZ adjust
            [JsonProperty("pm")] public int Pm { get; set; }     // 0=RTH, 1=pre-market (before 6:30am local)
        }

        /// <param name="candles">Mixed symbols, MUST be in chronological order (oldest first). Uses the most recent bar per symbol as "now".</param>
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

            // IMPORTANT: Input candles should already be in chronological order (oldest first)
            // Group by symbol, ensure ascending order, take last N bars, compute features at the last bar.
            var perSym = candles
                .Where(k => !string.IsNullOrWhiteSpace(k.Symbol))
                .GroupBy(k => k.Symbol.ToUpperInvariant())
                .Select(g => {
                    var ordered = g.OrderBy(c => c.DateTimeOpen).ToList(); // Ensure chronological order
                    return ordered.TakeLast(lookback).ToList(); // Take most recent N bars
                })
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

                // ATR (Average True Range) in basis points
                double atr14 = CalculateATR(win, 14);
                int atr14Bp = SafeBp(atr14, last.Closing);

                // RSI calculation
                double rsi14 = CalculateRSI(closes, 14);

                // MACD Signal (simplified - MACD line minus Signal line)
                double macdSignal = CalculateMACDSignal(closes, 12, 26, 9);

                // Bollinger Bands position (0 = lower band, 1 = upper band)
                double bbPosition = CalculateBBPosition(win, 20, 2.0);

                // Support/Resistance levels (simplified - using recent lows/highs)
                int nearSupportBp = CalculateNearSupport(win, last.Closing);
                int nearResistanceBp = CalculateNearResistance(win, last.Closing);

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
                    Atr14Bp = atr14Bp,
                    NewHigh20 = newHigh20,
                    NewLow20 = newLow20,
                    PosClosesLast5 = pos5,
                    PosClosesLast10 = pos10,
                    Rsi14 = Math.Round(rsi14, 1),
                    MacdSignal = Math.Round(macdSignal, 4),
                    BbPosition = Math.Round(bbPosition, 3),
                    NearSupportBp = nearSupportBp,
                    NearResistanceBp = nearResistanceBp,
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
            // Pre-market cutoff at 6:30 AM Pacific (when you start the bot)
            // Candles with DateTimeOpen before 6:30 AM are considered pre-market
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

        private static double CalculateATR(List<CandlestickTO> candles, int period) {
            if (candles.Count < period + 1) return 0;
            
            var trueRanges = new List<double>();
            for (int i = 1; i < candles.Count; i++) {
                var prev = candles[i - 1];
                var curr = candles[i];
                
                double tr1 = curr.High - curr.Low;
                double tr2 = Math.Abs(curr.High - prev.Closing);
                double tr3 = Math.Abs(curr.Low - prev.Closing);
                
                trueRanges.Add(Math.Max(tr1, Math.Max(tr2, tr3)));
            }
            
            // Simple moving average of true ranges
            return trueRanges.TakeLast(period).Average();
        }

        private static double CalculateRSI(double[] closes, int period) {
            if (closes.Length < period + 1) return 50; // Neutral RSI
            
            var gains = new List<double>();
            var losses = new List<double>();
            
            for (int i = 1; i < closes.Length; i++) {
                double change = closes[i] - closes[i - 1];
                gains.Add(change > 0 ? change : 0);
                losses.Add(change < 0 ? -change : 0);
            }
            
            double avgGain = gains.TakeLast(period).Average();
            double avgLoss = losses.TakeLast(period).Average();
            
            if (avgLoss == 0) return 100;
            double rs = avgGain / avgLoss;
            return 100 - (100 / (1 + rs));
        }

        private static double CalculateMACDSignal(double[] closes, int fastPeriod, int slowPeriod, int signalPeriod) {
            if (closes.Length < Math.Max(slowPeriod, signalPeriod) + 1) return 0;
            
            // Calculate EMAs
            double fastEMA = Ema(closes, fastPeriod);
            double slowEMA = Ema(closes, slowPeriod);
            double macdLine = fastEMA - slowEMA;
            
            // Simplified signal line (using EMA of MACD)
            // In practice, you'd need to store MACD values over time for proper signal line calculation
            return macdLine; // Simplified for now
        }

        private static double CalculateBBPosition(List<CandlestickTO> candles, int period, double stdDev) {
            if (candles.Count < period) return 0.5; // Middle position
            
            var closes = candles.TakeLast(period).Select(c => c.Closing).ToArray();
            double sma = closes.Average();
            double variance = closes.Select(c => Math.Pow(c - sma, 2)).Average();
            double standardDeviation = Math.Sqrt(variance);
            
            double upperBand = sma + (stdDev * standardDeviation);
            double lowerBand = sma - (stdDev * standardDeviation);
            
            double currentPrice = candles.Last().Closing;
            
            if (upperBand == lowerBand) return 0.5;
            
            return Math.Max(0, Math.Min(1, (currentPrice - lowerBand) / (upperBand - lowerBand)));
        }

        private static int CalculateNearSupport(List<CandlestickTO> candles, double currentPrice) {
            if (candles.Count < 10) return 0;
            
            // Find recent lows (simplified support detection)
            var recentLows = candles.TakeLast(20).Select(c => c.Low).ToArray();
            double supportLevel = recentLows.Min();
            
            return SafeBp(currentPrice, supportLevel);
        }

        private static int CalculateNearResistance(List<CandlestickTO> candles, double currentPrice) {
            if (candles.Count < 10) return 0;
            
            // Find recent highs (simplified resistance detection)
            var recentHighs = candles.TakeLast(20).Select(c => c.High).ToArray();
            double resistanceLevel = recentHighs.Max();
            
            return SafeBp(currentPrice, resistanceLevel);
        }
    }
}
