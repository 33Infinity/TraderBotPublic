namespace Trader.Models.CoinbasePro {
    public class CoinbaseProAuth : Model {
        public string Secret { get; set; }
        public string Key { get; set; }
        public string Passprase { get; set; }
        public string USDCAddress { get; set; }
        public string BTCAddress { get; set; }
    }
}