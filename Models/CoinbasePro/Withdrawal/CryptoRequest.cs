namespace Trader.Models.CoinbasePro.Withdrawal {
    public class CryptoRequest  {
        public double amount { get; set; }
        public string currency { get; set; }
        public string crypto_address { get; set; }
        public bool no_destination_tag { get; set; }
    }
}