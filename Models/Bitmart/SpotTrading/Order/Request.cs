namespace Trader.Models.Bitmart.SpotTrading.Order {
    public class Request : Model {
        public string symbol { get; set; }
        public string side { get; set; }
        public string type { get; set; }
        public string size { get; set; }
        public string price { get; set; }
    }
}