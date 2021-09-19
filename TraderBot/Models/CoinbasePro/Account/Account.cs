namespace Trader.Models.CoinbasePro.Account {
    public class Account : Model {
        public string id { get; set; }
        public string currency { get; set; }
        public string balance { get; set; }
        public string available { get; set; }
        public string hold { get; set; }
        public string profile_id { get; set; }
        public bool trading_enabled { get; set; }
    }
}