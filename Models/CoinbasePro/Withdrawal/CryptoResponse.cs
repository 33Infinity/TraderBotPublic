namespace Trader.Models.CoinbasePro.Withdrawal {
    public class CryptoResponse : Model {
        public string id { get; set; }
        public string amount { get; set; }
        public string currency { get; set; }
        public string fee { get; set; }
        public string subtotal { get; set; }
    }
}