namespace Trader.Models.BTCAlpha {
    public class Exchanges : Model {
        public int id { get; set; }
        public double timestamp { get; set; }
        public string pair { get; set; }
        public string price { get; set; }
        public string amount { get; set; }
        public string type { get; set; }
    }
}