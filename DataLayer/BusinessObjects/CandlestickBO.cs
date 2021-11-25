using DataAccessObjects;
using DataTransfterObjects;

namespace BusinessObjects {
    public class CandlestickBO : BusinessObject<CandlestickBO> {
        public string Exchange { get; set; }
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

        public override void Save() {
            var candlestickTO = CandlestickTO.New(Exchange, DateTimeOpen, DateTimeClose, Open, Close, High, Low, Volume);
            var candlestickDAO = new CandlestickDAO();
            candlestickDAO.Insert(candlestickTO);
        }

        public override void Update() {
            throw new NotImplementedException();
        }

        public static CandlestickBO New(string anExchange, DateTime anOpenTime, DateTime aCloseTime, double anOpen, double aClose, double aLow, double aHigh, double aVolume) 
            => new CandlestickBO(anExchange, anOpenTime, aCloseTime, anOpen, aClose, aHigh, aLow, aVolume);
        private CandlestickBO(string anExchange, DateTime anOpenTime, DateTime aCloseTime, double anOpen, double aClose, double aLow, double aHigh, double aVolume) {
            Exchange = anExchange;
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
