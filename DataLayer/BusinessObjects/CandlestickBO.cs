using BusinessObjects.Models;
using DataAccessObjects;
using DataTransfterObjects;

namespace BusinessObjects {
    public class CandlestickBO : BusinessObject<CandlestickBO>, ICloneable {
        public string Exchange { get; set; }
        public string Symbol { get; set; }
        public DateTime DateTimeOpen { get; set; }
        public DateTime DateTimeClose { get; set; }
        public double Open { get; set; }
        public double Close { get; set; }
        public double Low { get; set; }
        public double High { get; set; }
        public double Volume { get; set; }
        public double Bid { get; set; }
        public double Ask { get; set; }
        public double Rsi { get; set; }
        public double NumberOfTrades { get; set; }
        public double TakerBuyBaseAssetVolume { get; set; }
        public List<MovingAverage> MovingAverages { get; set; } = new List<MovingAverage>();
        public bool Bearish => Open > Close;
        public bool Bullish => Open < Close;

        public double Range => High - Low;
        public double OpenClosePercentOfRange => Math.Abs(Open - Close) / Range * 100;
        public bool Doji => OpenClosePercentOfRange < 20;
        public override void Delete() {
            throw new NotImplementedException();
        }

        public CandlestickBO() { }

        public override void Save() {
            var candlestickDAO = new CandlestickDAO();
            //var candlestickTO = null; //candlestickDAO.GetByExchangeSymbolDateTimeOpen(Exchange, Symbol, DateTimeOpen.ToString());
            
            var candlestickTO = CandlestickTO.New(Exchange, Symbol, DateTimeOpen, DateTimeClose, Open, Close, Low, High, Volume, Bid, Ask, NumberOfTrades, TakerBuyBaseAssetVolume);
            candlestickDAO.Insert(candlestickTO);
            //} else {
            //    candlestickTO.Opening = Open;
            //    candlestickTO.Closing = Close;
            //    candlestickTO.Low = Low;
            //    candlestickTO.High = High;
            //    candlestickTO.Bid = Bid;
            //    candlestickTO.Ask = Ask;
            //    candlestickDAO.Update(candlestickTO);
            //}
        }

        public override void Update() {
            var candlestickDAO = new CandlestickDAO();
            var candlestickTO = CandlestickTO.New(Exchange, Symbol, DateTimeOpen, DateTimeClose, Open, Close, Low, High, Volume, Bid, Ask, NumberOfTrades, TakerBuyBaseAssetVolume);
            candlestickDAO.Update(candlestickTO);
        }

        public static CandlestickBO New(string anExchange, string aSymbol, DateTime anOpenTime, DateTime aCloseTime, double anOpen,
            double aClose, double aLow, double aHigh, double aVolume, double aBid, double anAsk, double aNumberOfTrades, double aTakerBuyBaseAssetVolume) 
            => new CandlestickBO(anExchange, aSymbol, anOpenTime, aCloseTime, anOpen, aClose, aLow, aHigh, aVolume, aBid, anAsk, aNumberOfTrades, aTakerBuyBaseAssetVolume);

        public static CandlestickBO New(string anExchange, string aSymbol, DateTime anOpenTime, DateTime aCloseTime, double anOpen, double aClose,
            double aLow, double aHigh, double aVolume, double aBid, double anAsk, double aNumberOfTrades, double aTakerBuyBaseAssetVolume, double anRsi, List<MovingAverage> someMovingAverages)
            => new CandlestickBO(anExchange, aSymbol, anOpenTime, aCloseTime, anOpen, aClose, aLow, aHigh, aVolume, aBid, anAsk, aNumberOfTrades, aTakerBuyBaseAssetVolume, anRsi, someMovingAverages);
        private CandlestickBO(string anExchange, string aSymbol, DateTime anOpenTime, DateTime aCloseTime, double anOpen, double aClose,
            double aLow, double aHigh, double aVolume, double aBid, double anAsk, double aNumberOfTrades, double aTakerBuyBaseAssetVolume) {
            Exchange = anExchange;
            Symbol = aSymbol;
            DateTimeOpen = anOpenTime;
            DateTimeClose = aCloseTime;
            Open = anOpen;
            Close = aClose;
            Low = aLow;
            High = aHigh;
            Volume = aVolume;
            Bid = aBid;
            Ask = anAsk;
            NumberOfTrades = aNumberOfTrades;
            TakerBuyBaseAssetVolume = aTakerBuyBaseAssetVolume;
        }

        private CandlestickBO(string anExchange, string aSymbol, DateTime anOpenTime, DateTime aCloseTime, double anOpen, double aClose,
            double aLow, double aHigh, double aVolume, double aBid, double anAsk, double aNumberOfTrades, double aTakerBuyBaseAssetVolume, double anRsi, List<MovingAverage> someMovingAverages) {
            Exchange = anExchange;
            Symbol = aSymbol;
            DateTimeOpen = anOpenTime;
            DateTimeClose = aCloseTime;
            Open = anOpen;
            Close = aClose;
            Low = aLow;
            High = aHigh;
            Volume = aVolume;
            Bid = aBid;
            Ask = anAsk;
            NumberOfTrades= aNumberOfTrades;
            TakerBuyBaseAssetVolume= aTakerBuyBaseAssetVolume;
            Rsi = anRsi;
            MovingAverages = someMovingAverages;
        }

        public static void DeletePriorToDateByExchange(string anExchange, DateTime aDateTime) {
            var candlestickBOs = new List<CandlestickBO>();
            var candlestickDAO = new CandlestickDAO();
            var utcDateTime = aDateTime.ToUniversalTime();
            var candlestickTOs = candlestickDAO.GetPriorToDateByExchange(anExchange, utcDateTime);
            foreach (var candlestickTO in candlestickTOs) {
                candlestickDAO.Delete(candlestickTO);
            }
        }

        public static CandlestickBO GetLatestByExchangeSymbol(string anExchange, string aSymbol) {
            var candlestickDAO = new CandlestickDAO();
            var candlestickTO = candlestickDAO.GetLatestByExchangeSymbol(anExchange, aSymbol);
            if (candlestickTO == null) return new CandlestickBO();
            return new CandlestickBO(anExchange, aSymbol, candlestickTO.DateTimeOpen, candlestickTO.DateTimeClose, candlestickTO.Opening, candlestickTO.Closing, candlestickTO.Low,
                candlestickTO.High, candlestickTO.Volume, candlestickTO.Bid, candlestickTO.Ask, candlestickTO.NumberOfTrades, candlestickTO.TakerBuyBaseAssetVolume);
        }

        public MovingAverage MovingAverageByPeriodAndType(int aPeriod, string aType) => MovingAverages.First(eachAverage => eachAverage.Periods == aPeriod && eachAverage.MovingAverageType == aType);

        public object Clone() => (CandlestickBO)MemberwiseClone();
    }
}
