using Newtonsoft.Json;

namespace Trader.Models.CurrencyDotCom {
    public class Data : Model {
        [JsonProperty("BTC/USD")]
        public BTCUSD BTCUSD { get; set; }
    }
}