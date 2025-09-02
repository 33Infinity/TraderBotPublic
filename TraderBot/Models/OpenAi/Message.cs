using Newtonsoft.Json;

namespace Trader.Models.OpenAi {
    public class Message {
        [JsonProperty("role")]
        public string Role { get; set; }

        [JsonProperty("content")]
        public string Content { get; set; }
        public static Message New(string aRole, string aContent) => new Message(aRole, aContent);
        private Message(string aRole, string aContent) {
            Role = aRole;
            Content = aContent;
        }
        public Message() { }
    }
}
