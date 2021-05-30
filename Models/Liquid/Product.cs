namespace Trader.Models.Liquid {
    public class Product : Model {
        public string id { get; set; }
        public string product_type { get; set; }
        public string code { get; set; }
        public string name { get; set; }
        public double? market_ask { get; set; }
        public double? market_bid { get; set; }
        public int? indicator { get; set; }
        public string currency { get; set; }
        public string currency_pair_code { get; set; }
        public string symbol { get; set; }
        public object btc_minimum_withdraw { get; set; }
        public object fiat_minimum_withdraw { get; set; }
        public string pusher_channel { get; set; }
        public string taker_fee { get; set; }
        public string maker_fee { get; set; }
        public string low_market_bid { get; set; }
        public string high_market_ask { get; set; }
        public string volume_24h { get; set; }
        public string last_price_24h { get; set; }
        public string last_traded_price { get; set; }
        public string last_traded_quantity { get; set; }
        public string average_price { get; set; }
        public string quoted_currency { get; set; }
        public string base_currency { get; set; }
        public string tick_size { get; set; }
        public bool disabled { get; set; }
        public bool margin_enabled { get; set; }
        public bool cfd_enabled { get; set; }
        public bool perpetual_enabled { get; set; }
        public string last_event_timestamp { get; set; }
        public string timestamp { get; set; }
        public string multiplier_up { get; set; }
        public string multiplier_down { get; set; }
        public int? average_time_interval { get; set; }
        public bool progressive_tier_eligible { get; set; }
    }
}