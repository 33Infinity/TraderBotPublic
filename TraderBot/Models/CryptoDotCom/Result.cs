namespace Trader.Models.CryptoDotCom {
    public class Result : Model {
        public string instrument_name { get; set; }
        public Data data { get; set; }
    }
}