using System.Collections.Generic;

namespace Trader.Models.Bitmart.Public {
    public class Data : Model {
        public List<Ticker> tickers { get; set; }
        public long server_time { get; set; }
    }
}