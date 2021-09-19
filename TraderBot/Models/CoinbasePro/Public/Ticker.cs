using System;

namespace Trader.Models.CoinbasePro.Public {
    public class Ticker : Model {
        public int trade_id { get; set; }
        public string price { get; set; }
        public string size { get; set; }
        public string bid { get; set; }
        public string ask { get; set; }
        public string volume { get; set; }
        public DateTime time { get; set; }
    }
}