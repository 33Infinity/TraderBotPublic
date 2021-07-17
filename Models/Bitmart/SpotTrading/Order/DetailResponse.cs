namespace Trader.Models.Bitmart.SpotTrading.Order {
    public class DetailResponse {
        public string message { get; set; }
        public int code { get; set; }
        public string trace { get; set; }
        public Data data { get; set; }
    }
}