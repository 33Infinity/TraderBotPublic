using System;

namespace BusinessObjects {
    public class TradeBO : BusinessObject<TradeBO> {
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

        public TradeBO() { }

        private TradeBO(string aSymbol, string anExchange, double aStopLoss, double aTakeProfit, double aPurchasePrice, double aSellPrice, string aStatus, string aCoreSymbol) {
            Symbol = aSymbol;
            Exchange = anExchange;
            StopLoss = aStopLoss;
            TakeProfit = aTakeProfit;
            PurchasePrice = aPurchasePrice;
            SellPrice = aSellPrice;
            Status = aStatus;
            CoreSymbol = aCoreSymbol;
        }

        public static TradeBO New(string aSymbol, string anExchange, double aStopLoss, double aTakeProfit, double aPurchasePrice, double aSellPrice, string aStatus, string aCoreSymbol)
            => new TradeBO(aSymbol, anExchange, aStopLoss, aTakeProfit, aPurchasePrice, aSellPrice, aStatus, aCoreSymbol);

        public override void Save() {
            throw new NotImplementedException();
        }

        public override TradeBO Get() {
            throw new NotImplementedException();
        }

        public override void Delete() {
            throw new NotImplementedException();
        }

        public override void Update() {
            throw new NotImplementedException();
        }
    }
}