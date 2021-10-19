namespace Trader.Models.Binance {
    public class BinanceBottomReversal : Model {
        public string Symbol { get; set; }
        public string CoreSymbol { get; set; }
        public int Precision { get; set; }

        private BinanceBottomReversal(string aSymbol, string aCoreSymbol, int aPrecision) {
            Symbol = aSymbol;
            CoreSymbol = aCoreSymbol;
            Precision = aPrecision;
        }

        public BinanceBottomReversal() {
            //For serialization
        }

        public static BinanceBottomReversal New(string aSymbol, string aCoreSymbol, int aPrecision) => new BinanceBottomReversal(aSymbol, aCoreSymbol, aPrecision);
    }
}