using DataAccessObjects;
using DataTransfterObjects;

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
        public double Volume { get; set; }
        public double TotalVolume { get; set; }
        public double High { get; set; }
        public double TotalHigh { get; set; }
        public double Low { get; set; }
        public double TotalLow { get; set; }
        public double Bid { get; set; }
        public double Ask { get; set; }
        public double PercentRange { get; set; }
        public double TakerBuyBaseAssetVolume { get; set; }
        public double Rsi { get; set; }
        public double Shares { get; set; }
        public DateTime PurchaseDate { get; set; }
        public double QuoteBuyPrice { get; set; }
        public double QuoteSellPrice { get; set; }
        public string BuyReason { get; set; }
        public double Confidence { get; set; }

        public TradeBO() { }

        private TradeBO(string anExchange, string aSymbol, double aStopLoss, double aTakeProfit, double aPurchasePrice, double aSellPrice, string aStatus, string aCoreSymbol,
            double aVolume, double aTotalVolume, double aHigh, double aTotalHigh, double aLow, double aTotalLow, double aBid, double anAsk, double aPercentRange,
            double aTakerBuyBaseAssetVolume, double anRsi, double aNumberOfShares, DateTime aPurchaseDate, double aQuoteBuyPrice, double aQuoteSellPrice, string aBuyReason, double aConfidence) {
            Exchange = anExchange;
            Symbol = aSymbol;
            StopLoss = aStopLoss;
            TakeProfit = aTakeProfit;
            PurchasePrice = aPurchasePrice;
            SellPrice = aSellPrice;
            Status = aStatus;
            CoreSymbol = aCoreSymbol;
            Volume = aVolume;
            TotalVolume = aTotalVolume;
            High = aHigh;
            TotalHigh = aTotalHigh;
            Low = aLow;
            TotalLow = aTotalLow;
            Bid = aBid;
            Ask = anAsk;
            PercentRange = aPercentRange;
            TakerBuyBaseAssetVolume = aTakerBuyBaseAssetVolume;
            Rsi = anRsi;
            Shares = aNumberOfShares;
            PurchaseDate = aPurchaseDate;
            QuoteBuyPrice = aQuoteBuyPrice;
            QuoteSellPrice = aQuoteSellPrice;
            BuyReason = aBuyReason;
            Confidence = aConfidence;
        }

        public static TradeBO New(string anExchange, string aSymbol, double aStopLoss, double aTakeProfit, double aPurchasePrice, double aSellPrice, string aStatus, string aCoreSymbol,
            double aVolume, double aTotalVolume, double aHigh, double aTotalHigh, double aLow, double aTotalLow, double aBid, double anAsk, double aPercentRange,
            double aTakerBuyBaseAssetVolume, double anRsi, double aNumberOfShares, DateTime aPurchaseDate, double aQuoteBuyPrice, double aQuoteSellPrice, string aBuyReason, double aConfidence)
            => new TradeBO(anExchange, aSymbol, aStopLoss, aTakeProfit, aPurchasePrice, aSellPrice, aStatus, aCoreSymbol, aVolume, aTotalVolume, aHigh, aTotalHigh,
                aLow, aTotalLow, aBid, anAsk, aPercentRange, aTakerBuyBaseAssetVolume, anRsi, aNumberOfShares, aPurchaseDate, aQuoteBuyPrice, aQuoteSellPrice, aBuyReason, aConfidence);

        public static List<TradeBO> GetByExchangeStatus(string anExchange, string aStatus) {
            var tradeBOs = new List<TradeBO>();
            var tradeDAO = new TradeDAO();
            var tradeTOs = tradeDAO.GetByExchangeStatus(anExchange, aStatus);
            foreach (var tradeTO in tradeTOs) {
                tradeBOs.Add(TradeBO.New(anExchange, tradeTO.Symbol, tradeTO.StopLoss, tradeTO.TakeProfit, tradeTO.PurchasePrice, tradeTO.SellPrice, aStatus, tradeTO.CoreSymbol,
                    tradeTO.Volume, tradeTO.TotalVolume, tradeTO.High, tradeTO.TotalHigh, tradeTO.Low, tradeTO.TotalLow, tradeTO.Bid, tradeTO.Ask, tradeTO.PercentRange,
                    tradeTO.TakerBuyBaseAssetVolume, tradeTO.Rsi, tradeTO.Shares, tradeTO.PurchaseDate ?? DateTime.Now, tradeTO.QuoteBuyPrice, tradeTO.QuoteSellPrice, tradeTO.BuyReason, tradeTO.Confidence));
            }
            return tradeBOs;
        }

        public override void Save() {
            var tradeDAO = new TradeDAO();
            var tradeTO = TradeTO.New(Exchange, Symbol, StopLoss, TakeProfit, PurchasePrice, SellPrice, Status, Profit, CoreSymbol,
                Volume, TotalVolume, High, TotalHigh, Low, TotalLow, Bid, Ask, PercentRange, TakerBuyBaseAssetVolume, Rsi, Shares, PurchaseDate,
                QuoteBuyPrice, QuoteSellPrice, BuyReason, Confidence);
            tradeDAO.Insert(tradeTO);
        }

        public override void Delete() {
            throw new NotImplementedException();
        }
        public void UpdateStatus(string anOldStatus, string aNewStatus) {
            var tradeDAO = new TradeDAO();
            var tradeTO = tradeDAO.GetByExchangeStatusSymbol(Exchange, Status, Symbol);
            if (tradeTO != null) {
                var aTradeTOtoUpdate = TradeTO.New(tradeTO.RowId, tradeTO.DateTimeInsert, Exchange, Symbol, StopLoss,
                    TakeProfit, PurchasePrice, SellPrice, aNewStatus, Profit, CoreSymbol, Volume, TotalVolume, High, TotalHigh,
                    Low, TotalLow, Bid, Ask, PercentRange, TakerBuyBaseAssetVolume, Rsi, Shares, DateClosed, PurchaseDate, QuoteBuyPrice, QuoteSellPrice, BuyReason, Confidence);
                tradeDAO.Update(aTradeTOtoUpdate);
            }
        }
        public override void Update() {
            throw new NotImplementedException();
        }
    }
}