namespace Trader.Models.EXMO {
    public class BTCUSD : Model {
        public string buy_price { get; set; }
        public string sell_price { get; set; }
        public string last_trade { get; set; }
        public string high { get; set; }
        public string low { get; set; }
        public string avg { get; set; }
        public string vol { get; set; }
        public string vol_curr { get; set; }
        public int updated { get; set; }
    }
}