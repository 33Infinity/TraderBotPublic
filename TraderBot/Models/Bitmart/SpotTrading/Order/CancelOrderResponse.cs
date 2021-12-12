namespace Trader.Models.Bitmart.SpotTrading.Order {
    public class CancelOrderResponse : Model{
        public int code { get; set; }
        public string trace { get; set; }
        public string message { get; set; }
        public CancelOrderData data { get; set; }
    }
}
