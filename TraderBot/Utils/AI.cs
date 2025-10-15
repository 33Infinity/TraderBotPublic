using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using Trader.Static;
using Utilities;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Trader.Utils {
    public static class AI {
        // Optional: centralize your reason length cap
        private const int MaxReasonLen = 100;
        private static readonly Regex SymOk = new Regex(@"^[A-Z0-9._-]+$", RegexOptions.Compiled);

        /// <summary>
        /// Expects payloadJson shaped as:
        /// {
        ///   "SYM": {
        ///     "ret_1_bp": int, "ret_3_bp": int, "ret_5_bp": int, "ret_10_bp": int,
        ///     "ema3_gt_ema5": 0|1, "ema5_gt_ema8": 0|1, "ema8_gt_ema20": 0|1,
        ///     "dist_hh20_bp": int, "dist_ll20_bp": int,
        ///     "vol_z50": number, "body_ratio": number,
        ///     "new_high_20": 0|1, "new_low_20": 0|1,
        ///     "pos_closes_last5": int, "pos_closes_last10": int,
        ///     "minute": int (0..389), "pm": 0|1
        ///   },
        ///   ...
        /// }
        /// </summary>
        public static async Task<string> GetBuysAsync(string payloadJson) {
            try {
                var system =
@"You are an advanced scalping decision engine for 1-minute candle trading.

INPUT:
- A JSON object mapping ticker -> technical features at the current minute.
- Features include: returns (bps), EMAs, volume z-score, body ratios, momentum, volatility, support/resistance.
- All features are standardized: returns/distances in basis points, volume as z-score over 50 bars, minute=0..389, pm=0/1.

SCALPING STRATEGY PRIORITIES:
1. MOMENTUM SETUPS (Highest Priority):
   - Strong uptrend: ema3>ema5>ema8>ema20 (bull stack)
   - Volume confirmation: vol_z50 >= 1.0 (above average volume)
   - Pullback entry: dist_hh20_bp <= -30 (3%+ below recent high)
   - Momentum building: ret_3_bp >= 15, ret_5_bp >= 25
   - Recent strength: pos_closes_last5 >= 4

2. VOLATILITY BREAKOUTS (Medium Priority):
   - High volatility: atr_14_bp >= 200 (2%+ daily range)
   - Volume spike: vol_z50 >= 2.0
   - Clean break: new_high_20 == 1 with ret_1_bp >= 20
   - Low body ratio: body_ratio <= 0.4 (strong directional move)

3. MEAN REVERSION (Lower Priority):
   - Oversold bounce: rsi_14 <= 30, dist_ll20_bp <= -50
   - Volume confirmation: vol_z50 >= 1.5
   - Reversal signs: body_ratio >= 0.7 (strong close)

RISK FILTERS:
- Avoid low liquidity: vol_z50 < 0.5
- Avoid choppy markets: body_ratio > 0.8 consistently
- Pre-market caution: pm==1 requires higher confidence (>=0.75)
- Note: Manual operation 6:30am-12pm Pacific, no automatic time filtering

CONSTRAINTS:
- Return AT MOST 5 symbols, highest conviction first. Precision over recall.
- Output EXACTLY: {""decisions"":[[""SYM"",""REASON"",CONFIDENCE],...]}
- REASON ≤ 100 chars describing the setup type and key factors.
- CONFIDENCE in [0,1] with two decimals. Minimum 0.60 for regular hours, 0.75 for pre-market.
- If no setups meet criteria, return {""decisions"":[]}.";

                var messages = new List<Trader.Models.OpenAi.Message> {
                    Trader.Models.OpenAi.Message.New("system", system),
                    Trader.Models.OpenAi.Message.New("user", payloadJson)
                };

                // Strict response schema: {"decisions":[["SYM","REASON",CONFIDENCE],...]}
                var schemaJson = @"
{
  ""type"": ""object"",
  ""additionalProperties"": false,
  ""properties"": {
    ""decisions"": {
      ""type"": ""array"",
      ""minItems"": 0,
      ""maxItems"": 5,
      ""items"": {
        ""type"": ""array"",
        ""minItems"": 3,
        ""maxItems"": 3,
        ""prefixItems"": [
          { ""type"": ""string"", ""pattern"": ""^[A-Z0-9._-]+$"" },
          { ""type"": ""string"", ""minLength"": 1 },
          { ""type"": ""number"", ""minimum"": 0, ""maximum"": 1 }
        ],
        ""items"": { ""type"": ""null"" }
      }
    }
  },
  ""required"": [""decisions""]
}";

                var completionRequest = Trader.Models.OpenAi.Requests.Completion.New("gpt-5-mini", messages);

                // Keep mini deterministic/cheap: do not set temperature if your SDK advises not to.
                completionRequest.ResponseFormat = new Trader.Models.OpenAi.Requests.ResponseFormat {
                    Type = "json_schema",
                    JsonSchema = new Trader.Models.OpenAi.Requests.JsonSchema {
                        Name = "scalp_decisions",
                        Strict = true,
                        Schema = JsonConvert.DeserializeObject(schemaJson)
                    }
                };

                var url = $"{Globals.OPEN_AI_URL}/chat/completions";
                var body = completionRequest.ToJsonString();
                Debug.WriteLine($"calling gen ai with: {url} and body: {body}");

                var json = await Trader.Network.Requests.Request.PostWithAuth(
                    url, body, Globals.OPEN_AI_API_KEY, "application/json");

                var completionResponse = json.DeserializeObjectFromString<Trader.Models.OpenAi.Responses.Completion>();
                var raw = completionResponse?.Choices?[0]?.Message?.Content;
                if (string.IsNullOrWhiteSpace(raw)) return "[]";

                try {
                    // Expect {"decisions":[["SYM","reason",0.00],...]}
                    var obj = JObject.Parse(raw);
                    var arr = (obj["decisions"] as JArray) ?? new JArray();

                    // Sanitize tuples: SYM regex, reason length, confidence clamp/round
                    var cleaned = new JArray();

                    foreach (var item in arr) {
                        if (item is not JArray tuple || tuple.Count != 3) continue;

                        // 0) SYM
                        var sym = tuple[0]?.ToString() ?? "";
                        if (!SymOk.IsMatch(sym)) continue;

                        // 1) REASON (truncate to MaxReasonLen)
                        var reason = tuple[1]?.ToString() ?? "";
                        if (reason.Length > MaxReasonLen)
                            reason = reason.Substring(0, MaxReasonLen);

                        // 2) CONFIDENCE clamp/round
                        double conf = 0;
                        var t2 = tuple[2].Type;
                        if (t2 == JTokenType.Float || t2 == JTokenType.Integer) {
                            conf = tuple[2]!.Value<double>();
                        }
                        else {
                            // if it's not numeric, skip this item
                            continue;
                        }
                        conf = Math.Max(0, Math.Min(1, conf));
                        conf = Math.Round(conf, 2);

                        cleaned.Add(new JArray { sym, reason, conf });
                    }

                    // Return ONLY the decisions array (compat with your downstream)
                    return JsonConvert.SerializeObject(cleaned, Formatting.None);
                }
                catch {
                    return "[]";
                }
            }
            catch (Exception ex) {
                Debug.WriteLine($"gen ai exception: {ex.Message}");
                return "[]";
            }
        }
    }
}
