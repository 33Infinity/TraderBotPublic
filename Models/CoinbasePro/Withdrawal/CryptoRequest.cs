namespace Trader.Models.CoinbasePro.Withdrawal {
    public class CryptoRequest : Model {
        public double amount { get; set; }
        public string currency { get; set; }
        public string crypto_address { get; set; }
    }
}