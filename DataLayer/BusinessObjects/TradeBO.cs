using DataAccessObjects;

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

        public static TradeBO New(string anExchange, string aSymbol, double aStopLoss, double aTakeProfit, double aPurchasePrice, double aSellPrice, string aStatus, string aCoreSymbol)
            => new TradeBO(anExchange, aSymbol, aStopLoss, aTakeProfit, aPurchasePrice, aSellPrice, aStatus, aCoreSymbol);

        public static List<TradeBO> GetByExchangeStatus(string anExchange, string aStatus) {
            var tradeBOs = new List<TradeBO>();
            var tradeDAO = new TradeDAO();
            var tradeTOs = tradeDAO.GetByExchangeStatus(anExchange, aStatus);
            foreach (var tradeTO in tradeTOs) {
                tradeBOs.Add(TradeBO.New(anExchange, tradeTO.Symbol, tradeTO.StopLoss, tradeTO.TakeProfit, tradeTO.PurchasePrice, tradeTO.SellPrice, aStatus, tradeTO.CoreSymbol));
            }
            return tradeBOs;
        }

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