namespace Trader.Models.Bitmart.SpotTrading.Withdrawal {
    public class Request : Model {
        public string currency { get; set; }
        public string amount { get; set; }
        public string destination { get; set; }
        public string address { get; set; }
        public string address_memo { get; set; }
    }
}