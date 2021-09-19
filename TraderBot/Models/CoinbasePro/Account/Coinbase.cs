namespace Trader.Models.CoinbasePro.Account {
    public class Coinbase : Model {
        public string id { get; set; }
        public string name { get; set; }
        public string balance { get; set; }
        public string currency { get; set; }
        public string type { get; set; }
        public bool primary { get; set; }
        public bool active { get; set; }
    }
}