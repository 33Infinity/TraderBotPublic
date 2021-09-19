namespace Trader.Models.Bitmart.Public {
    public class Ticker : Model {
        public string symbol { get; set; }
        public string last_price { get; set; }
        public string quote_volume_24h { get; set; }
        public string base_volume_24h { get; set; }
        public string high_24h { get; set; }
        public string low_24h { get; set; }
        public string open_24h { get; set; }
        public string close_24h { get; set; }
        public string best_ask { get; set; }
        public string best_ask_size { get; set; }
        public string best_bid { get; set; }
        public string best_bid_size { get; set; }
        public string fluctuation { get; set; }
        public string url { get; set; }
    }
}