using System;

namespace Web.Models {
    public class Candlestick {
        public string Exchange { get; set; }
        public string Symbol { get; set; }
        public DateTime DateTimeOpen { get; set; }
        public DateTime DateTimeClose { get; set; }
        public double Open { get; set; }
        public double Close { get; set; }
        public double Low { get; set; }
        public double High { get; set; }
        public double Volume { get; set; }

        public static Candlestick New(string anExchange, string aSymbol, DateTime anOpenTime, DateTime aCloseTime, double anOpen, double aClose, double aLow, double aHigh, double aVolume)
            => new Candlestick(anExchange, aSymbol, anOpenTime, aCloseTime, anOpen, aClose, aHigh, aLow, aVolume);

        private Candlestick(string anExchange, string aSymbol, DateTime anOpenTime, DateTime aCloseTime,
            double anOpen, double aClose, double aLow, double aHigh, double aVolume) {
            Exchange = anExchange;
            Symbol = aSymbol;
            DateTimeOpen = anOpenTime;
            DateTimeClose = aCloseTime;
            Open = anOpen;
            Close = aClose;
            Low = aLow;
            High = aHigh;
            Volume = aVolume;
        }
    }
}
