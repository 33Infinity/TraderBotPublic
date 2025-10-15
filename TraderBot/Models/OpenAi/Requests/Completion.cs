using Newtonsoft.Json;
using System.Collections.Generic;

namespace Trader.Models.OpenAi.Requests {

    public class Completion {
        [JsonProperty("model")]
        public string Model { get; set; }

        [JsonProperty("messages")]
        public List<Message> Messages { get; set; }

        // Optional, but useful to bound output size
        [JsonProperty("max_tokens", NullValueHandling = NullValueHandling.Ignore)]
        public int? MaxTokens { get; set; }

        // Structured Outputs (JSON Schema)
        [JsonProperty("response_format", NullValueHandling = NullValueHandling.Ignore)]
        public ResponseFormat ResponseFormat { get; set; }

        public static Completion New(string aModel, List<Message> someMessages) => new Completion(aModel, someMessages);
        private Completion(string aModel, List<Message> someMessages) {
            Model = aModel;
            Messages = someMessages;
        }
        public Completion() { }

        public string ToJsonString() => JsonConvert.SerializeObject(this);
    }

    public class ResponseFormat {
        [JsonProperty("type")]
        public string Type { get; set; } // "json_schema"

        [JsonProperty("json_schema", NullValueHandling = NullValueHandling.Ignore)]
        public JsonSchema JsonSchema { get; set; }
    }

    public class JsonSchema {
        [JsonProperty("name")]
        public string Name { get; set; } // "scalp_decisions"

        [JsonProperty("strict")]
        public bool Strict { get; set; } = true;

        // Keep schema flexible as arbitrary JSON (JToken)
        [JsonProperty("schema")]
        public object Schema { get; set; }
    }
}
