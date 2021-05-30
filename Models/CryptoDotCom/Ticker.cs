namespace Trader.Models.CryptoDotCom {
    public class Ticker : Model {
        public int code { get; set; }
        public string method { get; set; }
        public Result result { get; set; }
    }
}