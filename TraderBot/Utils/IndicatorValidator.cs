using System;
using System.Collections.Generic;
using System.Linq;
using DataTransfterObjects;
using Trader.OpenAi;

namespace Trader.Utils {
    /// <summary>
    /// Utility class for validating technical indicator calculations
    /// Can be used to verify calculations against known reference values
    /// </summary>
    public static class IndicatorValidator {
        
        /// <summary>
        /// Validates all technical indicators for a given set of candles
        /// </summary>
        /// <param name="candles">List of candlestick data</param>
        /// <param name="symbol">Symbol name for logging</param>
        /// <returns>Validation results</returns>
        public static ValidationResults ValidateIndicators(List<CandlestickTO> candles, string symbol = "UNKNOWN") {
            var results = new ValidationResults { Symbol = symbol };
            
            if (candles == null || candles.Count == 0) {
                results.Errors.Add("No candle data provided");
                return results;
            }
            
            // Test ATR calculation
            try {
                var atr = CalculateATR(candles, 14);
                results.ATR = atr;
                if (atr <= 0 && candles.Count >= 15) {
                    results.Warnings.Add($"ATR is {atr:F4}, expected positive value");
                }
            } catch (Exception ex) {
                results.Errors.Add($"ATR calculation failed: {ex.Message}");
            }
            
            // Test RSI calculation
            try {
                var closes = candles.Select(c => c.Closing).ToArray();
                var rsi = CalculateRSI(closes, 14);
                results.RSI = rsi;
                if (rsi < 0 || rsi > 100) {
                    results.Errors.Add($"RSI is {rsi:F2}, expected 0-100 range");
                }
            } catch (Exception ex) {
                results.Errors.Add($"RSI calculation failed: {ex.Message}");
            }
            
            // Test EMA calculations
            try {
                var closes = candles.Select(c => c.Closing).ToArray();
                var ema3 = CalculateEMA(closes, 3);
                var ema5 = CalculateEMA(closes, 5);
                var ema8 = CalculateEMA(closes, 8);
                var ema20 = CalculateEMA(closes, 20);
                
                results.EMA3 = ema3;
                results.EMA5 = ema5;
                results.EMA8 = ema8;
                results.EMA20 = ema20;
                
                // Validate EMA ordering for trending data
                var isUptrend = ema3 > ema5 && ema5 > ema8 && ema8 > ema20;
                var isDowntrend = ema3 < ema5 && ema5 < ema8 && ema8 < ema20;
                
                if (!isUptrend && !isDowntrend) {
                    results.Warnings.Add("EMA ordering suggests ranging market");
                }
            } catch (Exception ex) {
                results.Errors.Add($"EMA calculation failed: {ex.Message}");
            }
            
            // Test Bollinger Bands
            try {
                var bbPosition = CalculateBBPosition(candles, 20, 2.0);
                results.BBPosition = bbPosition;
                if (bbPosition < 0 || bbPosition > 1) {
                    results.Errors.Add($"BB position is {bbPosition:F3}, expected 0-1 range");
                }
            } catch (Exception ex) {
                results.Errors.Add($"BB calculation failed: {ex.Message}");
            }
            
            // Test Volume Z-Score
            try {
                var volumes = candles.Select(c => c.Volume).ToArray();
                var volZ = CalculateVolumeZScore(volumes, 50);
                results.VolumeZScore = volZ;
                if (Math.Abs(volZ) > 5) {
                    results.Warnings.Add($"Volume z-score is {volZ:F2}, unusually high");
                }
            } catch (Exception ex) {
                results.Errors.Add($"Volume z-score calculation failed: {ex.Message}");
            }
            
            // Test Returns
            try {
                var closes = candles.Select(c => c.Closing).ToArray();
                results.Return1Bp = CalculateReturnBps(closes, 1);
                results.Return3Bp = CalculateReturnBps(closes, 3);
                results.Return5Bp = CalculateReturnBps(closes, 5);
                results.Return10Bp = CalculateReturnBps(closes, 10);
            } catch (Exception ex) {
                results.Errors.Add($"Return calculation failed: {ex.Message}");
            }
            
            // Test FeatureRequestBuilder integration
            try {
                var json = FeatureRequestBuilder.BuildJson(candles);
                if (string.IsNullOrEmpty(json)) {
                    results.Errors.Add("FeatureRequestBuilder returned empty JSON");
                } else {
                    var features = Newtonsoft.Json.JsonConvert.DeserializeObject<Dictionary<string, FeatureRequestBuilder.SymFeat>>(json);
                    if (features == null || features.Count == 0) {
                        results.Errors.Add("Failed to deserialize feature JSON");
                    } else {
                        results.FeatureCount = features.Count;
                    }
                }
            } catch (Exception ex) {
                results.Errors.Add($"FeatureRequestBuilder failed: {ex.Message}");
            }
            
            results.IsValid = results.Errors.Count == 0;
            return results;
        }
        
        /// <summary>
        /// Validates indicators for multiple symbols
        /// </summary>
        public static Dictionary<string, ValidationResults> ValidateMultipleSymbols(List<CandlestickTO> allCandles) {
            var results = new Dictionary<string, ValidationResults>();
            
            var groupedBySymbol = allCandles.GroupBy(c => c.Symbol);
            
            foreach (var group in groupedBySymbol) {
                var symbol = group.Key;
                var symbolCandles = group.OrderBy(c => c.DateTimeOpen).ToList();
                
                results[symbol] = ValidateIndicators(symbolCandles, symbol);
            }
            
            return results;
        }
        
        // Helper methods (same as in FeatureRequestBuilder)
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
            
            return trueRanges.TakeLast(period).Average();
        }
        
        private static double CalculateRSI(double[] closes, int period) {
            if (closes.Length < period + 1) return 50;
            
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
        
        private static double CalculateEMA(double[] series, int span) {
            if (series.Length == 0) return 0;
            
            double alpha = 2.0 / (span + 1.0);
            double ema = series[0];
            for (int i = 1; i < series.Length; i++) {
                ema += alpha * (series[i] - ema);
            }
            return ema;
        }
        
        private static double CalculateBBPosition(List<CandlestickTO> candles, int period, double stdDev) {
            if (candles.Count < period) return 0.5;
            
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
        
        private static double CalculateVolumeZScore(double[] volumes, int window) {
            if (volumes.Length < Math.Max(2, 10)) return 0;
            
            var volWin = volumes.TakeLast(Math.Min(window, volumes.Length)).ToArray();
            double mean = volWin.Average();
            double variance = volWin.Select(v => Math.Pow(v - mean, 2)).Average();
            double stdDev = Math.Sqrt(variance);
            
            return stdDev > 0 ? (volWin[^1] - mean) / stdDev : 0;
        }
        
        private static int CalculateReturnBps(double[] closes, int n) {
            if (closes.Length <= n) return 0;
            var prev = closes[^(n + 1)];
            var curr = closes[^1];
            if (prev == 0) return 0;
            return (int)Math.Round(10000.0 * ((curr - prev) / prev));
        }
    }
    
    public class ValidationResults {
        public string Symbol { get; set; } = "";
        public bool IsValid { get; set; }
        public List<string> Errors { get; set; } = new List<string>();
        public List<string> Warnings { get; set; } = new List<string>();
        
        // Indicator values
        public double ATR { get; set; }
        public double RSI { get; set; }
        public double EMA3 { get; set; }
        public double EMA5 { get; set; }
        public double EMA8 { get; set; }
        public double EMA20 { get; set; }
        public double BBPosition { get; set; }
        public double VolumeZScore { get; set; }
        public int Return1Bp { get; set; }
        public int Return3Bp { get; set; }
        public int Return5Bp { get; set; }
        public int Return10Bp { get; set; }
        public int FeatureCount { get; set; }
        
        public override string ToString() {
            var result = $"Symbol: {Symbol}\n";
            result += $"Valid: {IsValid}\n";
            
            if (Errors.Count > 0) {
                result += $"Errors: {string.Join(", ", Errors)}\n";
            }
            
            if (Warnings.Count > 0) {
                result += $"Warnings: {string.Join(", ", Warnings)}\n";
            }
            
            result += $"ATR: {ATR:F4}\n";
            result += $"RSI: {RSI:F2}\n";
            result += $"EMA3: {EMA3:F2}, EMA5: {EMA5:F2}, EMA8: {EMA8:F2}, EMA20: {EMA20:F2}\n";
            result += $"BB Position: {BBPosition:F3}\n";
            result += $"Volume Z-Score: {VolumeZScore:F2}\n";
            result += $"Returns (bps): 1={Return1Bp}, 3={Return3Bp}, 5={Return5Bp}, 10={Return10Bp}\n";
            result += $"Features Generated: {FeatureCount}\n";
            
            return result;
        }
    }
}


