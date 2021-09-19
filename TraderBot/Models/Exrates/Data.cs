namespace Trader.Models.Exrates {
    public class Data : Model {
        public int id { get; set; }
        public string pair { get; set; }
        public string last { get; set; }
        public int open { get; set; }
        public int close { get; set; }
        public string high { get; set; }
        public string low { get; set; }
        public string volume_24H { get; set; }
        public object min_trade { get; set; }
    }
}