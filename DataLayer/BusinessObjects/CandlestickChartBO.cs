using Utilities;
using DataAccessObjects;

namespace BusinessObjects {
    public class CandlestickChartBO : BusinessObject<CandlestickChartBO> {
        public string Symbol { get; set; }
        public List<CandlestickBO> Candlesticks { get; set; }
        public int Precision { get; set; } = 0;
        public double Rsi { get; set; }
        public double AverageVolume { get; set; }
        public double Vwap { get; set; }



        private CandlestickChartBO(string aSymbol, List<CandlestickBO> someCandleSticks, int aPrecision, double anRsi, double aAverageVolume, double aVwap) {
            Symbol = aSymbol;
            Candlesticks = someCandleSticks;
            Precision = aPrecision;
            Rsi = anRsi;
            AverageVolume = aAverageVolume;
            Vwap = aVwap;
        }



        public static CandlestickChartBO New(string aSymbol, List<CandlestickBO> someCandleSticks, int aPrecision) {
            var gainCounter = 0;
            var lossCounter = 0;
            double totalGain = 0;
            double totalLoss = 0;
            var totalVolume = 0;
            double totalPriceAndVolume = 0;
            foreach (var candleStick in someCandleSticks) {
                totalVolume += candleStick.Volume.ToInteger();
                totalPriceAndVolume += candleStick.Open * candleStick.Volume;
                if (candleStick.Open > candleStick.Close) {
                    totalGain += candleStick.Open - candleStick.Close;
                    gainCounter++;
                }
                if (candleStick.Open < candleStick.Close)
                {
                    totalLoss += candleStick.Close - candleStick.Open;
                    lossCounter++;
                }
            }
            if(totalLoss == 0 || totalGain == 0 || lossCounter == 0 || gainCounter == 0) return new CandlestickChartBO(aSymbol, someCandleSticks, aPrecision, double.MaxValue, 0, 0);
            var averageGain = totalGain / 500;
            var averageLoss = totalLoss / 500;
            var rs = averageGain / averageLoss;
            var rsi = 100 - (100 / (1 + rs));
            var vwap = totalPriceAndVolume / totalVolume;
            return new CandlestickChartBO(aSymbol, someCandleSticks, aPrecision, rsi, totalVolume/someCandleSticks.Count, vwap);
        }

        public static CandlestickChartBO GetByExchangeSymbol(string anExchange, string aSymbol, int aPrecision) {
            var candlestickBOs = new List<CandlestickBO>();
            var candlestickDAO = new CandlestickDAO();
            var candlestickTOs = candlestickDAO.GetByExchangeSymbol(anExchange, aSymbol);
            foreach (var candlestickTo in candlestickTOs) {
                candlestickBOs.Add(CandlestickBO.New(anExchange, candlestickTo.Symbol, candlestickTo.DateTimeOpen, candlestickTo.DateTimeClose,
                    candlestickTo.Opening, candlestickTo.Closing, candlestickTo.Low, candlestickTo.High, candlestickTo.Volume));
            }
            return New(aSymbol, candlestickBOs, aPrecision);
        }

        public override void Save() {
            throw new NotImplementedException();
        }

        public override CandlestickChartBO Get() {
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