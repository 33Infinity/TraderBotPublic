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
@"You are a scalping decision engine.

INPUT:
- A JSON object mapping ticker -> features at the current minute (one row per symbol).
- Every feature is standardized: returns/distances in basis points (bps), volume as a z-score over 50 bars, minute=0..389, pm=0/1.
- Feature keys:
  ret_1_bp, ret_3_bp, ret_5_bp, ret_10_bp,
  ema3_gt_ema5, ema5_gt_ema8, ema8_gt_ema20,
  dist_hh20_bp, dist_ll20_bp, vol_z50, body_ratio,
  new_high_20, new_low_20, pos_closes_last5, pos_closes_last10,
  minute, pm.

GOAL:
- Decide which symbols to BUY right now based solely on these features.
- Favor 'pullback in uptrend with volume' over 'fresh breakout chase':
  * Prefer ema3>ema5>ema8 (bull stack), vol_z50 >= 0.5, dist_hh20_bp <= -20 (below recent high),
    ret_5_bp >= 10, body_ratio <= 0.6, pos_closes_last5 >= 3.
  * Deprioritize new_high_20==1 unless there is a pullback context (dist_hh20_bp <= -20 and body_ratio <= 0.5).
- Time-of-day: be cautious in the first 10 minutes (minute<10) and last 10 minutes (minute>379).

CONSTRAINTS:
- Return AT MOST 5 symbols, highest conviction first. Precision over recall.
- Output EXACTLY a minified JSON object: {""decisions"":[[""SYM"",""REASON"",CONFIDENCE],...]}.
- REASON ≤ 100 chars.
- CONFIDENCE in [0,1] (two decimals preferred).
- If no buys, return {""decisions"":[]} and nothing else.";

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
