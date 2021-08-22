namespace Trader.Models.Bitmart.SpotTrading.Order {
    public class Request {
        public string symbol { get; set; }
        public string side { get; set; }
        public string type { get; set; }
        public string size { get; set; }
        public string notional { get; set; }
        public string price { get; set; }
    }
}