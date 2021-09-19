using System;

namespace Trader.Models {
    public class MemCache : Model {
        public string Key { get; set; }
        public string Value { get; set; }
        public DateTime? ExpirationDate { get; set; }
    }
}