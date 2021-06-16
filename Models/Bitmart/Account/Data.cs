using System.Collections.Generic;

namespace Trader.Models.Bitmart.Account {
    public class Data : Model {
        public string currency { get; set; }
        public string chain { get; set; }
        public string address { get; set; }
        public string address_memo { get; set; }
        public List<Wallet> wallet { get; set; }
    }
}