namespace Trader.Models.Binance {
    public class BinanceBottomReversal : Model {
        public string Symbol { get; set; }
        public string CoreSymbol { get; set; }

        private BinanceBottomReversal(string aSymbol, string aCoreSymbol) {
            Symbol = aSymbol;
            CoreSymbol = aCoreSymbol;
        }

        public BinanceBottomReversal() {
            //For serialization
        }

        public static BinanceBottomReversal New(string aSymbol, string aCoreSymbol) => new BinanceBottomReversal(aSymbol, aCoreSymbol);
    }
}