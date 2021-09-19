using System;

namespace Trader.Models.CoinbasePro.Public {
    public class Time : Model {
        public DateTime iso { get; set; }
        public double epoch { get; set; }
    }
}