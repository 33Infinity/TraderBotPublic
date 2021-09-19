namespace Trader.Models.Bitmart.SpotTrading.Withdrawal {
    public class Response : Model {
        public int code { get; set; }
        public string trace { get; set; }
        public string message { get; set; }
        public Data data { get; set; }
    }
}