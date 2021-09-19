namespace Trader.Models.CoinbasePro.Conversion {
    public class Response : Model {
        public string id { get; set; }
        public string amount { get; set; }
        public string from_account_id { get; set; }
        public string to_account_id { get; set; }
        public string from { get; set; }
        public string to { get; set; }
    }
}