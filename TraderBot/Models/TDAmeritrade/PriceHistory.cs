using Newtonsoft.Json;
using System.Collections.Generic;

namespace Trader.Models.TDAmeritrade {
    public class PriceHistory {
        //[JsonProperty("candles")]
        public List<Candle> candles { get; set; }

        //[JsonProperty("empty")]
        public bool empty { get; set; }

        //[JsonProperty("symbol")]
        public string symbol { get; set; }
    }
}
