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
        public DateTime? PurchaseDate { get; set; }
        public double QuoteBuyPrice { get; set; }
        public double QuoteSellPrice { get; set; }
        public string BuyReason { get; set; }
        public double Confidence { get; set; }
        public override string TableName => TABLENAME;
        public override List<Parameter> Params { get; set; }

        private TradeTO(int? aRowId, DateTime? aDateTimeInsert, string anExchange, string aSymbol, double aStopLoss, double aTakeProfit,
            double aPurchasePrice, double aSellPrice, string aStatus, double aProfit, string aCoreSymbol,
            double aVolume, double aTotalVolume, double aHigh, double aTotalHigh, double aLow, double aTotalLow, double aBid, double anAsk,
            double aPercentRange, double aTakerBuyBaseAssetVolume, double anRsi, double aNumberOfShares, DateTime? aDatetimeClosed = null,
            DateTime? aPurchaseDate = null, double aQuoteBuyPrice = 0, double aQuoteSellPrice = 0, string aBuyReason = "", double aConfidence = 0) {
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
            DateClosed = aDatetimeClosed != null ? aDatetimeClosed?.ToUniversalTime() : null;
            QuoteBuyPrice = aQuoteBuyPrice;
            QuoteSellPrice = aQuoteSellPrice;
            BuyReason = aBuyReason;
            Confidence = aConfidence;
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
            Params.Add(Parameter.New(nameof(Volume), Volume));
            Params.Add(Parameter.New(nameof(TotalVolume), TotalVolume));
            Params.Add(Parameter.New(nameof(High), High));
            Params.Add(Parameter.New(nameof(TotalHigh), TotalHigh));
            Params.Add(Parameter.New(nameof(Low), Low));
            Params.Add(Parameter.New(nameof(TotalLow), TotalLow));
            Params.Add(Parameter.New(nameof(Bid), Bid));
            Params.Add(Parameter.New(nameof(Ask), Ask));
            Params.Add(Parameter.New(nameof(PercentRange), PercentRange));
            Params.Add(Parameter.New(nameof(TakerBuyBaseAssetVolume), TakerBuyBaseAssetVolume));
            Params.Add(Parameter.New(nameof(Rsi), Rsi));
            Params.Add(Parameter.New(nameof(Shares), Shares));
            Params.Add(Parameter.New(nameof(DateClosed), DateClosed));
            Params.Add(Parameter.New(nameof(PurchaseDate), PurchaseDate));
            Params.Add(Parameter.New(nameof(QuoteBuyPrice), QuoteBuyPrice));
            Params.Add(Parameter.New(nameof(QuoteSellPrice), QuoteSellPrice));
            Params.Add(Parameter.New(nameof(BuyReason), BuyReason));
            Params.Add(Parameter.New(nameof(Confidence), Confidence));
        }

        public override void UpdateParams() {
            Params = new List<Parameter>
            {
                Parameter.New(nameof(Exchange), Exchange),
                Parameter.New(nameof(Symbol), Symbol),
                Parameter.New(nameof(StopLoss), StopLoss),
                Parameter.New(nameof(TakeProfit), TakeProfit),
                Parameter.New(nameof(PurchasePrice), PurchasePrice),
                Parameter.New(nameof(SellPrice), SellPrice),
                Parameter.New(nameof(Status), Status),
                Parameter.New(nameof(CoreSymbol), CoreSymbol),
                Parameter.New(nameof(Profit), Profit),
                Parameter.New(nameof(Balance), Balance),
                Parameter.New(nameof(Volume), Volume),
                Parameter.New(nameof(TotalVolume), TotalVolume),
                Parameter.New(nameof(High), High),
                Parameter.New(nameof(TotalHigh), TotalHigh),
                Parameter.New(nameof(Low), Low),
                Parameter.New(nameof(TotalLow), TotalLow),
                Parameter.New(nameof(Bid), Bid),
                Parameter.New(nameof(Ask), Ask),
                Parameter.New(nameof(PercentRange), PercentRange),
                Parameter.New(nameof(TakerBuyBaseAssetVolume), TakerBuyBaseAssetVolume),
                Parameter.New(nameof(Rsi), Rsi),
                Parameter.New(nameof(Shares), Shares),
                Parameter.New(nameof(DateClosed), DateClosed),
                Parameter.New(nameof(PurchaseDate), PurchaseDate),
                Parameter.New(nameof(QuoteBuyPrice), QuoteBuyPrice),
                Parameter.New(nameof(QuoteSellPrice), QuoteSellPrice),
                Parameter.New(nameof(BuyReason), BuyReason),
                Parameter.New(nameof(Confidence), Confidence)
            };
        }


        public static TradeTO New(string anExchange, string aSymbol, double aStopLoss, double aTakeProfit, double aPurchasePrice, double aSellPrice, string aStatus, double aProfit, string aCoreSymbol,
            double aVolume, double aTotalVolume, double aHigh, double aTotalHigh, double aLow, double aTotalLow, double aBid, double anAsk, double aPercentRange, double aTakerBuyBaseAssetVolume,
            double anRsi, double aNumberOfShares, DateTime aPurchaseDate, double aQuoteBuyPrice, double aQuoteSellPrice, string aBuyReason, double aConfidence)
            => new TradeTO(null, null, anExchange, aSymbol, aStopLoss, aTakeProfit, aPurchasePrice, aSellPrice, aStatus, aProfit, aCoreSymbol, aVolume, aTotalVolume, aHigh, aTotalHigh, aLow,
                aTotalLow, aBid, anAsk, aPercentRange, aTakerBuyBaseAssetVolume, anRsi, aNumberOfShares, null, aPurchaseDate, aQuoteBuyPrice, aQuoteSellPrice, aBuyReason, aConfidence);
        public static TradeTO New(int? aRowId, DateTime? aDateTimeInsert, string anExchange, string aSymbol, double aStopLoss, double aTakeProfit, double aPurchasePrice,
            double aSellPrice, string aStatus, double aProfit, string aCoreSymbol, double aVolume, double aTotalVolume, double aHigh, double aTotalHigh, double aLow, 
            double aTotalLow, double aBid, double anAsk, double aPercentRange, double aTakerBuyBaseAssetVolume, double anRsi, double aNumberOfShares, DateTime? aDatetimeClosed=null,
            DateTime? aPurchaseDate = null, double aQuoteBuyPrice = 0, double aQuoteSellPrice = 0, string aBuyReason = "", double aConfidence = 0)
            => new TradeTO(aRowId, aDateTimeInsert, anExchange, aSymbol, aStopLoss, aTakeProfit, aPurchasePrice, aSellPrice, aStatus, aProfit, aCoreSymbol,
                aVolume, aTotalVolume, aHigh, aTotalHigh, aLow, aTotalLow, aBid, anAsk, aPercentRange, aTakerBuyBaseAssetVolume, anRsi, aNumberOfShares, aDatetimeClosed, aPurchaseDate,
                aQuoteBuyPrice, aQuoteSellPrice, aBuyReason, aConfidence);
    }
}
