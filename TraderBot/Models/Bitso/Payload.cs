using System;

namespace Trader.Models.Bitso {
    public class Payload : Model {
        public string high { get; set; }
        public string last { get; set; }
        public DateTime created_at { get; set; }
        public string book { get; set; }
        public string volume { get; set; }
        public string vwap { get; set; }
        public string low { get; set; }
        public string ask { get; set; }
        public string bid { get; set; }
        public string change_24 { get; set; }
    }
}