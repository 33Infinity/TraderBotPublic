namespace DataTransfterObjects {
    public class TradingPairTO : DataTransferObject {
        public static string TABLENAME = "TradingPair";
        public string Exchange { get; set; }
        public string Symbol { get; set; }

        public override List<Parameter> Params { get; set; }
        public override string TableName => TABLENAME;

        public static TradingPairTO New(string anExchange, string aSymbol) => new TradingPairTO(anExchange, aSymbol);
        private TradingPairTO(string anExchange, string aSymbol) {
            Exchange = anExchange;
            Symbol = aSymbol;
            Params = new List<Parameter>();
            Params.Add(Parameter.New(nameof(Exchange), Exchange));
            Params.Add(Parameter.New(nameof(Symbol), Symbol));
        }
    }
}
