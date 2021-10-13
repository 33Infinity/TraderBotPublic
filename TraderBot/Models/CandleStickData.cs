using System.Collections.Generic;

namespace Trader.Models {
    public class CandleStickData : Model {
        public string Symbol { get; set; }
        public List<CandleStick> CandleSticks { get; set; }

        private CandleStickData(string aSymbol, List<CandleStick> someCandleSticks) {
            Symbol = aSymbol;
            CandleSticks = someCandleSticks;
        }

        public static CandleStickData New(string aSymbol, List<CandleStick> someCandleSticks) => new CandleStickData(aSymbol, someCandleSticks);
    }
}