using System.Collections.Generic;

namespace Web.Models {
    public class CandlestickChart {
        public string Exchange { get; set; }
        public string Symbol { get; set; }
        public List<Candlestick> Candlesticks {  get; set; }
        private CandlestickChart(string anExchange, string aSymbol, List<Candlestick> someCandlesticks) {
            Exchange = anExchange;
            Symbol = aSymbol;
            Candlesticks = someCandlesticks;
        }
        public static CandlestickChart New(string anExchange, string aSymbol, List<Candlestick> someCandlesticks) 
            => new CandlestickChart(anExchange, aSymbol, someCandlesticks);
    }
}
