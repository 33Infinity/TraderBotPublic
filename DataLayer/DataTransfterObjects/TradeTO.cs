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
        public DateTime DateClosed { get; set; }
        public override string TableName => TABLENAME;
        public override List<Parameter> Params { get; set; }
        private TradeTO(string anExchange, string aSymbol, double aStopLoss, double aTakeProfit, double aPurchasePrice, double aSellPrice, string aStatus, string aCoreSymbol) {
            Symbol = aSymbol;
            Exchange = anExchange;
            StopLoss = aStopLoss;
            TakeProfit = aTakeProfit;
            PurchasePrice = aPurchasePrice;
            SellPrice = aSellPrice;
            Status = aStatus;
            CoreSymbol = aCoreSymbol;
        }

        public static TradeTO New(string anExchange, string aSymbol, double aStopLoss, double aTakeProfit, double aPurchasePrice, double aSellPrice, string aStatus, string aCoreSymbol)
            => new TradeTO(anExchange, aSymbol, aStopLoss, aTakeProfit, aPurchasePrice, aSellPrice, aStatus, aCoreSymbol);
    }
}
