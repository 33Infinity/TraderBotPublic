namespace Trader.Models.TDAmeritrade {
    public class Candle {
        public double close { get; set; }
        public long datetime { get; set; }
        public double high { get; set; }
        public double low { get; set; }
        public double open { get; set; }
        public double volume { get; set; }
    }
}
