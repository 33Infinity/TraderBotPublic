namespace Trader.Models.Bitmart.Account {
    public class Account : Model {
        public string message { get; set; }
        public int code { get; set; }
        public string trace { get; set; }
        public Data data { get; set; }
    }
}