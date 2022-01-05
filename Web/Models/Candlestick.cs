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
        public double Rsi { get; set; }

        public static Candlestick New(string anExchange, string aSymbol, DateTime anOpenTime, DateTime aCloseTime, double anOpen, double aClose, double aLow, double aHigh, double aVolume, double anRsi)
            => new Candlestick(anExchange, aSymbol, anOpenTime, aCloseTime, anOpen, aClose, aHigh, aLow, aVolume, anRsi);

        private Candlestick(string anExchange, string aSymbol, DateTime anOpenTime, DateTime aCloseTime,
            double anOpen, double aClose, double aLow, double aHigh, double aVolume, double anRsi) {
            Exchange = anExchange;
            Symbol = aSymbol;
            DateTimeOpen = anOpenTime;
            DateTimeClose = aCloseTime;
            Open = anOpen;
            Close = aClose;
            Low = aLow;
            High = aHigh;
            Volume = aVolume;
            Rsi = anRsi;
        }
    }
}
