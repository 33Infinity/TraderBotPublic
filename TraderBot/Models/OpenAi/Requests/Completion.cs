using Newtonsoft.Json;
using System.Collections.Generic;

namespace Trader.Models.OpenAi.Requests {
    public class Completion {
        [JsonProperty("model")]
        public string Model { get; set; }

        [JsonProperty("messages")]
        public List<Message> Messages { get; set; }

        [JsonProperty("temperature")]
        public double Temperature { get; set; }

        public static Completion New(string aModel, List<Message> someMessages, double aTemperature) => new Completion(aModel, someMessages, aTemperature);
        private Completion(string aModel, List<Message> someMessages, double aTemperature) {
            Model = aModel;
            Messages = someMessages;
            Temperature = aTemperature;
        }
        public Completion() { }

    }
}
