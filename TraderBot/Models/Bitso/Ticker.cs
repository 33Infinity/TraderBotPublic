using System.Collections.Generic;

namespace Trader.Models.Bitso {
    public class Ticker : Model {
        public bool success { get; set; }
        public Payload payload { get; set; }
    }
}