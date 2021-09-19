using System;

namespace Trader.Models.CoinbasePro.Deposit {
    public class Deposit : Model {
        public string id { get; set; }
        public string address { get; set; }
        public string destination_tag { get; set; }
        public AddressInfo address_info { get; set; }
        public DateTime created_at { get; set; }
        public DateTime updated_at { get; set; }
        public string network { get; set; }
        public string resource { get; set; }
        public string deposit_uri { get; set; }
        public bool exchange_deposit_address { get; set; }
    }
}