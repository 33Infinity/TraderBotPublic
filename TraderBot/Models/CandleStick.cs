using System;

namespace Trader.Models {
    public class CandleStick {
        public decimal High { get; set; }
        public decimal Low { get; set; }
        public decimal Open { get; set; }
        public decimal Close { get; set; }
        public decimal Volume { get; set; }

        public bool Bearish => Open > Close;
        public bool Bullish => Open < Close;

        public decimal Range => High - Low;
        public decimal OpenClosePercentOfRange => Math.Abs(Open - Close) / Range * 100;
        public bool Doji => OpenClosePercentOfRange < 20;


        private CandleStick(decimal aHigh, decimal aLow, decimal anOpen, decimal aClose, decimal aVolume) {
            High = aHigh;
            Low = aLow;
            Open = anOpen;
            Close = aClose;
            Volume = aVolume;
        }

        public static CandleStick New(decimal aHigh, decimal aLow, decimal anOpen, decimal aClose, decimal aVolume) => new CandleStick(aHigh, aLow, anOpen, aClose, aVolume);
    }
}