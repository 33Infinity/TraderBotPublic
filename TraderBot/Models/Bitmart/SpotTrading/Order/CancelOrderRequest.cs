namespace Trader.Models.Bitmart.SpotTrading.Order {
    public class CancelOrderRequest : Model {
        public string symbol { get; set; }
        public int order_id { get; set; }
    }
}
