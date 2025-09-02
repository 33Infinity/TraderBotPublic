using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json;
using DataTransfterObjects;
using Newtonsoft.Json.Linq; // CandlestickTO

namespace Trader.OpenAi {
    // ---------- Compact DTOs ----------
    public sealed class PayloadCfg {
        [JsonProperty("bar")] public string Bar { get; set; } = "1m";
        [JsonProperty("n")] public int N { get; set; }
        [JsonProperty("ord")] public string Ord { get; set; } = "asc"; // arrays are oldest->newest
    }

    public sealed class SymbolBlock {
        [JsonProperty("s")] public string S { get; set; } = ""; // symbol
        [JsonProperty("o")] public double[] O { get; set; } = Array.Empty<double>();
        [JsonProperty("c")] public double[] C { get; set; } = Array.Empty<double>();
        [JsonProperty("h")] public double[] H { get; set; } = Array.Empty<double>();
        [JsonProperty("l")] public double[] L { get; set; } = Array.Empty<double>();
        [JsonProperty("v")] public double[] V { get; set; } = Array.Empty<double>();
        [JsonProperty("pm")] public int[] Pm { get; set; } = Array.Empty<int>(); // 0=RTH, 1=pre-market
    }

    public sealed class CandleRequest {
        [JsonProperty("cfg")] public PayloadCfg Cfg { get; set; } = new();
        [JsonProperty("syms")] public List<SymbolBlock> Syms { get; set; } = new();
    }

    // ---------- Builder ----------
    public static class CandleRequestBuilder {
        /// <summary>
        /// Build a minified columnar payload from a mixed list of CandlestickTO.
        /// Assumes bars are completed. Time is only used to compute the PM flag; we do not send times.
        /// </summary>
        /// <param name="aCandles">All symbols mixed; any order.</param>
        /// <param name="aLookback">Bars per symbol to include (e.g., 50).</param>
        /// <param name="aPriceDecimals">Round O/H/L/C to this many decimals (3–5 typical).</param>
        /// <param name="aRoundVolumeToInt">If true, rounds volume to 0 decimals to cut tokens.</param>
        /// <param name="aIsPreMarket">Optional override for PM detection; defaults to ET < 9:30.</param>
        public static string BuildJson(
            IEnumerable<CandlestickTO> aCandles,
            int aLookback = 50,
            int aPriceDecimals = 4,
            bool aRoundVolumeToInt = true,
            Func<DateTime, bool> aIsPreMarket = null) {
            if (aCandles == null) throw new ArgumentNullException(nameof(aCandles));

            var isPm = aIsPreMarket ?? DefaultIsPreMarket;

            // Group by symbol (UPPER), normalize ASC, take last N
            var perSymbolSlices = aCandles
                .Where(k => !string.IsNullOrWhiteSpace(k.Symbol))
                .GroupBy(k => k.Symbol.ToUpperInvariant())
                .Select(g => NormalizeAscending(g).TakeLast(aLookback).ToList())
                .Where(list => list.Count > 0)
                .ToList();

            var req = new CandleRequest {
                Cfg = new PayloadCfg { Bar = "1m", N = perSymbolSlices.FirstOrDefault()?.Count ?? 0, Ord = "asc" },
                Syms = new List<SymbolBlock>(perSymbolSlices.Count)
            };

            foreach (var slice in perSymbolSlices) {
                var n = slice.Count;
                var o = new double[n];
                var c = new double[n];
                var h = new double[n];
                var l = new double[n];
                var v = new double[n];
                var pm = new int[n];

                for (int i = 0; i < n; i++) {
                    var k = slice[i];
                    o[i] = Round(k.Opening, aPriceDecimals);
                    c[i] = Round(k.Closing, aPriceDecimals);
                    h[i] = Round(k.High, aPriceDecimals);
                    l[i] = Round(k.Low, aPriceDecimals);
                    v[i] = aRoundVolumeToInt ? Math.Round(k.Volume, 0, MidpointRounding.AwayFromZero) : k.Volume;
                    pm[i] = isPm(k.DateTimeOpen) ? 1 : 0; // PM flag from open time
                }

                req.Syms.Add(new SymbolBlock {
                    S = slice[0].Symbol.ToUpperInvariant(),
                    O = o,
                    C = c,
                    H = h,
                    L = l,
                    V = v,
                    Pm = pm
                });
            }

            // Minified JSON (ignore nulls)
            var settings = new JsonSerializerSettings {
                NullValueHandling = NullValueHandling.Ignore,
                Formatting = Formatting.None
            };
            return JsonConvert.SerializeObject(req, settings);
        }

        // ----- Helpers -----

        private static List<CandlestickTO> NormalizeAscending(IEnumerable<CandlestickTO> aRaw) {
            // Oldest -> newest; drop exact-duplicate DateTimeOpen rows
            var asc = aRaw
                .OrderBy(x => x.DateTimeOpen)
                .GroupBy(x => x.DateTimeOpen)
                .Select(g => g.First())
                .ToList();

            // Optional: sanity check for overlaps (strictly monotonic increasing opens)
            for (int i = 1; i < asc.Count; i++) {
                if (asc[i].DateTimeOpen <= asc[i - 1].DateTimeOpen)
                    throw new InvalidOperationException("Non-ascending or duplicate candle times detected after normalization.");
            }
            return asc;
        }

        private static double Round(double v, int decimals)
            => Math.Round(v, decimals, MidpointRounding.AwayFromZero);

        /// <summary>
        /// Default U.S. equities pre-market: before 9:30 AM ET.
        /// Treats after-hours as RTH (pm=0). Customize via aIsPreMarket if needed.
        /// </summary>
        private static bool DefaultIsPreMarket(DateTime aBarTime) {
            // Normalize to UTC
            DateTime dtUtc = aBarTime.Kind switch {
                DateTimeKind.Utc => aBarTime,
                DateTimeKind.Local => aBarTime.ToUniversalTime(),
                _ => DateTime.SpecifyKind(aBarTime, DateTimeKind.Utc)
            };

            // Windows vs Linux TZ ids
            TimeZoneInfo et;
            try { et = TimeZoneInfo.FindSystemTimeZoneById("Eastern Standard Time"); }
            catch { et = TimeZoneInfo.FindSystemTimeZoneById("America/New_York"); }

            var etTime = TimeZoneInfo.ConvertTimeFromUtc(dtUtc, et).TimeOfDay;
            return etTime < new TimeSpan(9, 30, 0);
        }

        [JsonConverter(typeof(BuyDecisionArrayConverter))]
        public sealed class BuyDecision {
            public string Symbol { get; set; } = "";
            public string Reason { get; set; } = "";
        }

        // Converts from ["SYM","REASON"] to BuyDecision
        public sealed class BuyDecisionArrayConverter : JsonConverter<BuyDecision> {
            public override BuyDecision ReadJson(JsonReader reader, Type objectType, BuyDecision existingValue, bool hasExistingValue, JsonSerializer serializer) {
                var arr = JArray.Load(reader);
                if (arr.Count < 2 || arr[0].Type != JTokenType.String || arr[1].Type != JTokenType.String)
                    throw new JsonSerializationException("Expected [\"SYM\",\"REASON\"]");

                return new BuyDecision {
                    Symbol = arr[0]!.ToString(),
                    Reason = arr[1]!.ToString()
                };
            }

            public override void WriteJson(JsonWriter writer, BuyDecision value, JsonSerializer serializer) {
                // Only needed if you ever want to serialize back to array form:
                writer.WriteStartArray();
                writer.WriteValue(value.Symbol);
                writer.WriteValue(value.Reason);
                writer.WriteEndArray();
            }
        }

        public static class BuyDecisionParser {
            /// <summary>
            /// Parse assistant output (a JSON array of ["SYM","REASON"] items).
            /// Returns empty list for "[]".
            /// Throws JsonSerializationException if invalid.
            /// </summary>
            public static List<BuyDecision> Parse(string assistantText) {
                if (string.IsNullOrWhiteSpace(assistantText)) return new List<BuyDecision>();
                var settings = new JsonSerializerSettings { NullValueHandling = NullValueHandling.Ignore };
                return JsonConvert.DeserializeObject<List<BuyDecision>>(assistantText, settings) ?? new List<BuyDecision>();
            }
        }
    }
}
