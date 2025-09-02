using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Trader.Static;
using Trader.Utils;
using Utilities;

namespace Trader.Utils {
    public static class AI {
        public static async Task<string> GetBuysAsync(string payloadJson) {
            try {
                var system =
                @"You are a scalping decision engine. Use ONLY the provided 1-minute candles: arrays o,c,h,l,v and per-bar pm (0 = regular hours, 1 = pre-market).
        Data order: arrays are ASCENDING (index 0 = oldest, last index = most recent). All bars are COMPLETED.
        Task: Decide which symbols to BUY right now based solely on these arrays. Return at most 5 symbols, highest conviction first.
        Output EXACTLY a minified JSON array of up to 5 items, each [""SYM"",""REASON""]. 
        No extra text. If no buys, return [].

        ";

                        var messages = new List<Trader.Models.OpenAi.Message> {
                    Trader.Models.OpenAi.Message.New("system", system),
                    Trader.Models.OpenAi.Message.New("user", payloadJson) // <-- your compact data blob
                };

                var completionRequest = Trader.Models.OpenAi.Requests.Completion
                    .New("gpt-5-mini", messages, 0.0); // temp=0 for deterministic decisions
                                                       // If your request type supports it, also set: max_tokens=256, top_p=1, seed=1337

                var url = $"{Globals.OPEN_AI_URL}/chat/completions";
                var body = completionRequest.ToJsonString();
                Debug.WriteLine($"calling gen ai with: {url} and body: {body}");

                var json = await Trader.Network.Requests.Request.PostWithAuth(
                    url, body, Globals.OPEN_AI_API_KEY, "application/json");

                var completionResponse = json.DeserializeObjectFromString<Trader.Models.OpenAi.Responses.Completion>();
                return completionResponse?.Choices[0].Message.Content ?? "[]";
            }
            catch (Exception ex) {
                Debug.WriteLine($"gen ai exception: {ex.Message}");
                return "[]";
            }
        }


    }
}
