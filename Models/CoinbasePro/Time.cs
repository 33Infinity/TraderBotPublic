using System;

namespace Trader.Models.CoinbasePro {
    public class Time : Model {
        public DateTime iso { get; set; }
        public double epoch { get; set; }
    }
}