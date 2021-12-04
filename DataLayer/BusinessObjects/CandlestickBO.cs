using DataAccessObjects;
using DataTransfterObjects;

namespace BusinessObjects {
    public class CandlestickBO : BusinessObject<CandlestickBO> {
        public string Exchange { get; set; }
        public string Symbol { get; set; }
        public DateTime DateTimeOpen { get; set; }
        public DateTime DateTimeClose { get; set; }
        public double Open { get; set; }
        public double Close { get; set; }
        public double Low { get; set; }
        public double High { get; set; }
        public double Volume { get; set; }
        public override void Delete() {
            throw new NotImplementedException();
        }

        public override CandlestickBO Get() {
            return new CandlestickBO();
        }

        public static List<CandlestickBO> GetByExchangeSymbol(string anExchange, string aSymbol) {
            var candlestickBOs = new List<CandlestickBO>();
            var candlestickDAO = new CandlestickDAO();
            var candlestickTOs = candlestickDAO.GetByExchangeSymbol(anExchange, aSymbol);
            foreach (var candlestickTo in candlestickTOs) {
                candlestickBOs.Add(new CandlestickBO(anExchange, candlestickTo.Symbol, candlestickTo.DateTimeOpen, candlestickTo.DateTimeClose,
                    candlestickTo.Opening, candlestickTo.Closing, candlestickTo.Low, candlestickTo.High, candlestickTo.Volume));
            }
            return candlestickBOs;
        }

        public override void Save() {
            var candlestickDAO = new CandlestickDAO();
            var candlestickTO = candlestickDAO.GetByExchangeSymbolDateTimeOpen(Exchange, Symbol, DateTimeOpen.ToString());
            if(candlestickTO == null) {
                candlestickTO = CandlestickTO.New(Exchange, Symbol, DateTimeOpen, DateTimeClose, Open, Close, High, Low, Volume);
                candlestickDAO.Insert(candlestickTO);
            } else {
                candlestickDAO.Update(candlestickTO);
            }
        }

        public override void Update() {
            throw new NotImplementedException();
        }

        public static CandlestickBO New(string anExchange, string aSymbol, DateTime anOpenTime, DateTime aCloseTime, double anOpen, double aClose, double aLow, double aHigh, double aVolume) 
            => new CandlestickBO(anExchange, aSymbol, anOpenTime, aCloseTime, anOpen, aClose, aHigh, aLow, aVolume);
        private CandlestickBO(string anExchange, string aSymbol, DateTime anOpenTime, DateTime aCloseTime, double anOpen, double aClose, double aLow, double aHigh, double aVolume) {
            Exchange = anExchange;
            Symbol = aSymbol;
            DateTimeOpen = anOpenTime;
            DateTimeClose = aCloseTime;
            Open = anOpen;
            Close = aClose;
            Low = aLow;
            High = aHigh;
            Volume = aVolume;
        }
        private CandlestickBO() { }


    }
}
