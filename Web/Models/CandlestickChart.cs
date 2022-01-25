using System.Collections.Generic;

namespace Web.Models {
    public class CandlestickChart {
        public string Exchange { get; set; }
        public string Symbol { get; set; }
        public double SupportLine { get; set; }
        public double ResistanceLine { get; set; }
        public List<Candlestick> Candlesticks {  get; set; }
        public double High { get; set; }
        public double Low { get; set; }
        private CandlestickChart(string anExchange, string aSymbol, List<Candlestick> someCandlesticks, double aSupportLine, double aResistanceLine, double aHigh, double aLow) {
            Exchange = anExchange;
            Symbol = aSymbol;
            Candlesticks = someCandlesticks;
            SupportLine = aSupportLine;
            ResistanceLine = aResistanceLine;
            High = aHigh;
            Low = aLow;
        }
        public static CandlestickChart New(string anExchange, string aSymbol, List<Candlestick> someCandlesticks, double aSupportLine, double aResistanceLine, double aHigh, double aLow) 
            => new CandlestickChart(anExchange, aSymbol, someCandlesticks, aSupportLine, aResistanceLine, aHigh, aLow);
    }
}
