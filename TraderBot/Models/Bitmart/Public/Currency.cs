namespace Trader.Models.Bitmart.Public {
    public class Currency : Model {
        public string message { get; set; }
        public int code { get; set; }
        public string trace { get; set; }
        public Data data { get; set; }
    }
}