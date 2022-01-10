namespace DataTransfterObjects {
    public class TradeTO : DataTransferObject {
        public static string TABLENAME = "Trade";
        public string Symbol { get; set; }
        public string Exchange { get; set; }
        public double StopLoss { get; set; }
        public double TakeProfit { get; set; }
        public double PurchasePrice { get; set; }
        public double SellPrice { get; set; }
        public string Status { get; set; }
        public string CoreSymbol { get; set; }
        public double Profit { get; set; }
        public double Balance { get; set; }
        public DateTime? DateClosed { get; set; }
        public override string TableName => TABLENAME;
        public override List<Parameter> Params { get; set; }

        private TradeTO(int? aRowId, DateTime? aDateTimeInsert, string anExchange, string aSymbol, double aStopLoss, double aTakeProfit,
            double aPurchasePrice, double aSellPrice, string aStatus, double aProfit, string aCoreSymbol, DateTime? aDatetimeClosed = null) {
            Symbol = aSymbol;
            Exchange = anExchange;
            StopLoss = aStopLoss;
            TakeProfit = aTakeProfit;
            PurchasePrice = aPurchasePrice;
            SellPrice = aSellPrice;
            Status = aStatus;
            Profit = aProfit;
            CoreSymbol = aCoreSymbol;
            RowId = aRowId;
            DateTimeInsert = aDateTimeInsert;
            DateClosed = aDatetimeClosed != null ? aDatetimeClosed?.ToUniversalTime() : null;
            Params = new List<Parameter>();
            Params.Add(Parameter.New(nameof(Exchange), Exchange));
            Params.Add(Parameter.New(nameof(Symbol), Symbol));
            Params.Add(Parameter.New(nameof(StopLoss), StopLoss));
            Params.Add(Parameter.New(nameof(TakeProfit), TakeProfit));
            Params.Add(Parameter.New(nameof(PurchasePrice), PurchasePrice));
            Params.Add(Parameter.New(nameof(SellPrice), SellPrice));
            Params.Add(Parameter.New(nameof(Status), Status));
            Params.Add(Parameter.New(nameof(CoreSymbol), CoreSymbol));
            Params.Add(Parameter.New(nameof(Profit), Profit));
            Params.Add(Parameter.New(nameof(Balance), Balance));
            Params.Add(Parameter.New(nameof(DateClosed), DateClosed));
        }

        public static TradeTO New(string anExchange, string aSymbol, double aStopLoss, double aTakeProfit, double aPurchasePrice, double aSellPrice, string aStatus, double aProfit, string aCoreSymbol)
            => new TradeTO(null, null, anExchange, aSymbol, aStopLoss, aTakeProfit, aPurchasePrice, aSellPrice, aStatus, aProfit, aCoreSymbol);
        public static TradeTO New(int? aRowId, DateTime? aDateTimeInsert, string anExchange, string aSymbol, double aStopLoss, double aTakeProfit, double aPurchasePrice, double aSellPrice, string aStatus, double aProfit, string aCoreSymbol, DateTime? aDatetimeClosed=null)
            => new TradeTO(aRowId, aDateTimeInsert, anExchange, aSymbol, aStopLoss, aTakeProfit, aPurchasePrice, aSellPrice, aStatus, aProfit, aCoreSymbol, aDatetimeClosed);
    }
}
