namespace Trader.Models {
    public class Trade : Model {
        public string Symbol { get; set; }
        public string Exchange { get; set; }
        public decimal StopLoss { get; set; }
        public decimal TakeProfit { get; set; }
        public decimal PurchasePrice { get; set; }
        public decimal SellPrice { get; set; }
        public string Status { get; set; }
        public string CoreSymbol { get; set; }

        private Trade(string aSymbol, string anExchange, decimal aStopLoss, decimal aTakeProfit, decimal aPurchasePrice, decimal aSellPrice, string aStatus, string aCoreSymbol) {
            Symbol = aSymbol;
            Exchange = anExchange;
            StopLoss = aStopLoss;
            TakeProfit = aTakeProfit;
            PurchasePrice = aPurchasePrice;
            SellPrice = aSellPrice;
            Status = aStatus;
            CoreSymbol = aCoreSymbol;
        }

        public static Trade New(string aSymbol, string anExchange, decimal aStopLoss, decimal aTakeProfit, decimal aPurchasePrice, decimal aSellPrice, string aStatus, string aCoreSymbol)
            => new Trade(aSymbol, anExchange, aStopLoss, aTakeProfit, aPurchasePrice, aSellPrice, aStatus, aCoreSymbol);
    }
}