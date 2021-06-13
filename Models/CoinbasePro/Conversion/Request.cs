namespace Trader.Models.CoinbasePro.Conversion {
    public class Request : Model {
        public string from { get; set; }
        public string to { get; set; }
        public string amount { get; set; }
    }
}