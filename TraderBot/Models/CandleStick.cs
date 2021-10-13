namespace Trader.Models {
    public class CandleStick {
        public decimal High { get; set; }
        public decimal Low { get; set; }
        public decimal Open { get; set; }
        public decimal Close { get; set; }

        private CandleStick(decimal aHigh, decimal aLow, decimal anOpen, decimal aClose) {
            High = aHigh;
            Low = aLow;
            Open = anOpen;
            Close = aClose;
        }

        public static CandleStick New(decimal aHigh, decimal aLow, decimal anOpen, decimal aClose) => new CandleStick(aHigh, aLow, anOpen, aClose);
    }
}