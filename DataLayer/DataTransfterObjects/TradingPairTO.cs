namespace DataTransfterObjects {
    public class TradingPairTO : DataTransferObject {
        public static string TABLENAME = "TradingPair";
        public string Exchange { get; set; }
        public string Symbol { get; set; }

        public override List<Parameter> Params { get; set; }
        public override string TableName => TABLENAME;

        public static class ColumnNames {
            public const string EXCHANGE = "Exchange";
            public const string SYMBOL = "Symbol";
        }

        public static TradingPairTO New(string anExchange, string aSymbol) => new TradingPairTO(anExchange, aSymbol);
        private TradingPairTO(string anExchange, string aSymbol) {
            Exchange = anExchange;
            Symbol = aSymbol;
        }
    }
}
