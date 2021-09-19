namespace Trader.Models.Bitmart {
    public class BitmartAuth : Model {
        public string Secret { get; set; }
        public string Key { get; set; }
        public string Memo { get; set; }
        public string USDCAddress { get; set; }
        public string BTCAddress { get; set; }
    }
}