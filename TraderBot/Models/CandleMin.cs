using Newtonsoft.Json;
using System;

namespace Trader.Models {
    public class CandleMin {
        [JsonProperty("s")]
        public string Symbol { get; set; }

        [JsonProperty("t")]
        public DateTime Time { get; set; }

        [JsonProperty("o")]
        public decimal Open { get; set; }

        [JsonProperty("h")]
        public decimal High { get; set; }

        [JsonProperty("l")]
        public decimal Low { get; set; }

        [JsonProperty("c")]
        public decimal Close { get; set; }

        [JsonProperty("v")]
        public decimal Volume { get; set; }

        public static CandleMin New(DateTime time, decimal open, decimal high, decimal low, decimal close, decimal volume)
            => new CandleMin(time, open, high, low, close, volume);

        private CandleMin(DateTime time, decimal open, decimal high, decimal low, decimal close, decimal volume) {
            Time = time;
            Open = open;
            High = high;
            Low = low;
            Close = close;
            Volume = volume;
        }
    }
}
