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
        public double MA7 { get; set; }
        public double MA25 { get; set; }

        public static Candlestick New(string anExchange, string aSymbol, DateTime anOpenTime, DateTime aCloseTime, double anOpen, double aClose,
            double aLow, double aHigh, double aVolume, double anRsi, double anMA7, double anMA25)
            => new Candlestick(anExchange, aSymbol, anOpenTime, aCloseTime, anOpen, aClose, aHigh, aLow, aVolume, anRsi, anMA7, anMA25);

        private Candlestick(string anExchange, string aSymbol, DateTime anOpenTime, DateTime aCloseTime,
            double anOpen, double aClose, double aHigh, double aLow, double aVolume, double anRsi, double anMA7, double anMA25) {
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
            MA7 = anMA7;
            MA25 = anMA25;
        }
    }
}
