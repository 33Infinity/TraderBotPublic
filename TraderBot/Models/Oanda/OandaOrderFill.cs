namespace Trader.Models.Oanda {
    public class OandaOrderFill {
        public string instrument { get; set; }
        public string units { get; set; }
        public string price { get; set; }
        public string time { get; set; }
        public string tradeOpenedID { get; set; }
    }
}
