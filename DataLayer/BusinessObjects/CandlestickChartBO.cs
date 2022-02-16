using Utilities;
using DataAccessObjects;
using BusinessObjects.Models;

namespace BusinessObjects {
    public class CandlestickChartBO : BusinessObject<CandlestickChartBO> {
        public string Symbol { get; set; }
        public List<CandlestickBO> Candlesticks { get; set; }
        public List<CandlestickBO> HeikenAshiCandlesticks { get; set; }
        public int Precision { get; set; } = 0;
        public double AverageVolume { get; set; }
        public double Vwap { get; set; }
        public double SupportLine { get; set; }
        public double ResistanceLine { get; set; }
        public int Interval { get; set; }
        public double Volume { get; set; }
        public double High { get; set; }
        public double Low { get; set; }
        public double PercentRange => Increase / Low * 100;
        private double Increase => High - Low;

        public CandlestickChartBO() { }

        private CandlestickChartBO(string aSymbol, List<CandlestickBO> someCandleSticks, int aPrecision, double aAverageVolume, double aVwap, double aSupportLine,
            double aResistanceline, int anInterval, double aVolume, double aHigh, double aLow) {
            Symbol = aSymbol;
            Candlesticks = someCandleSticks;
            Precision = aPrecision;
            AverageVolume = aAverageVolume;
            Vwap = aVwap;
            SupportLine = aSupportLine;
            ResistanceLine = aResistanceline;
            Interval = anInterval;
            Volume = aVolume;
            High = aHigh;
            Low = aLow;
            HeikenAshiCandlesticks = BuildHeikenAshiFromTraditional(someCandleSticks);
        }



        public static CandlestickChartBO New(string aSymbol, List<CandlestickBO> someCandleSticks, int aPrecision, int anInterval) {
            var gainCounter = 0;
            var lossCounter = 0;
            var totalVolume = 0;
            double totalPriceAndVolume = 0;
            var high = (double)0;
            var low = double.MaxValue;
            var close = someCandleSticks[someCandleSticks.Count - 1].Close;
            foreach (var candleStick in someCandleSticks) {
                if (candleStick.High > high) high = candleStick.High;
                if (candleStick.Low < low) low = candleStick.Low;
                totalVolume += candleStick.Volume.ToInteger();
                totalPriceAndVolume += candleStick.Open * candleStick.Volume;
                if (candleStick.Open > candleStick.Close) gainCounter++;
                if (candleStick.Open < candleStick.Close) lossCounter++;
            }
            if(lossCounter == 0 || gainCounter == 0) return new CandlestickChartBO(aSymbol, someCandleSticks, aPrecision, double.MaxValue, 0, 0, 0, 1, 0, 0, 0);
            var vwap = totalPriceAndVolume / totalVolume;
            var pivot = (high + low + close) / 3;
            var supportLine = pivot * 2 - high;
            var resistanceLine = pivot * 2 - low;
            return new CandlestickChartBO(aSymbol, someCandleSticks, aPrecision, 
                totalVolume/someCandleSticks.Count, vwap, supportLine, resistanceLine, anInterval, totalVolume, high, low);
        }

        public static CandlestickChartBO GetByExchangeSymbol(string anExchange, string aSymbol, int aPrecision, int anInterval, int aDuration) {
            var candlestickBOs = new List<CandlestickBO>();
            var candlestickDAO = new CandlestickDAO();
            var dateTimeOpen = DateTime.Now.AddMinutes(aDuration * -1).ToUniversalTime();
            var candlestickTOs = candlestickDAO.GetByExchangeSymbolGetByExchangeSymbol(anExchange, aSymbol, dateTimeOpen.ToString());
            CandlestickBO lastCandlestickBO = null;
            for (int i=0; i<candlestickTOs.Count; i+= anInterval) {
                if (i + anInterval >= candlestickTOs.Count) continue;
                var beginningIndex = i;
                var endingIndex = i + anInterval - 1;
                var symbol = candlestickTOs[i].Symbol;
                var openDate = candlestickTOs[beginningIndex].DateTimeOpen;
                var closeDate = candlestickTOs[endingIndex].DateTimeClose;
                var openPrice = candlestickTOs[i].Opening;
                var closePrice = candlestickTOs[endingIndex].Closing;
                var low = double.MaxValue;
                var high = (double)0;
                var volume = (double)0;
                var bid = candlestickTOs[beginningIndex].Bid;
                var ask = candlestickTOs[beginningIndex].Ask;
                var numberOfTrades = candlestickTOs[beginningIndex].NumberOfTrades;
                var takerBuyBaseAssetVolume = candlestickTOs[beginningIndex].TakerBuyBaseAssetVolume;
                for (int j=0; j<anInterval; j++) {
                    var localTO = candlestickTOs[i + j];
                    if (localTO.Low < low) low = localTO.Low; 
                    if(localTO.High > high) high = localTO.High;
                    volume += localTO.Volume;
                }
                double rsiTotalGain = 0;
                double rsiTotalLoss = 0;
                var index = candlestickBOs.Count - 1;
                if (candlestickBOs.Count > 14) {
                    for (int j = 0; j < 14; j++) {
                        var candleStick = candlestickBOs[index--];
                        if (candleStick.Open > candleStick.Close) rsiTotalGain += candleStick.Open - candleStick.Close;
                        if (candleStick.Open < candleStick.Close) rsiTotalLoss += candleStick.Close - candleStick.Open;
                    }
                }
                var rsi = (double)0;
                if (rsiTotalGain == 0) rsi = 1;
                if (rsiTotalLoss == 0) rsi = 0;
                if (rsiTotalGain != 0 && rsiTotalLoss != 0) {
                    var averageGain = rsiTotalGain / candlestickBOs.Count;
                    var averageLoss = rsiTotalLoss / candlestickBOs.Count;
                    var rs = averageGain / averageLoss;
                    rsi = 100 - (100 / (1 + rs));
                }
                var simpleMovingAverages = new List<MovingAverage>();
                simpleMovingAverages.Add(MovingAverage.New(3, CalculateSimpleMovingAverageForPreviousXPeriods(candlestickBOs, 3), MovingAverageType.SIMPLE));
                simpleMovingAverages.Add(MovingAverage.New(6, CalculateSimpleMovingAverageForPreviousXPeriods(candlestickBOs, 6), MovingAverageType.SIMPLE));
                simpleMovingAverages.Add(MovingAverage.New(7, CalculateSimpleMovingAverageForPreviousXPeriods(candlestickBOs, 7), MovingAverageType.SIMPLE));
                simpleMovingAverages.Add(MovingAverage.New(9, CalculateSimpleMovingAverageForPreviousXPeriods(candlestickBOs, 9), MovingAverageType.SIMPLE));
                simpleMovingAverages.Add(MovingAverage.New(21, CalculateSimpleMovingAverageForPreviousXPeriods(candlestickBOs, 21), MovingAverageType.SIMPLE));
                simpleMovingAverages.Add(MovingAverage.New(77, CalculateSimpleMovingAverageForPreviousXPeriods(candlestickBOs, 77), MovingAverageType.SIMPLE));
                simpleMovingAverages.Add(MovingAverage.New(230, CalculateSimpleMovingAverageForPreviousXPeriods(candlestickBOs, 230), MovingAverageType.SIMPLE));

                var exponentialMovingAverages = new List<MovingAverage>();
                exponentialMovingAverages.Add(MovingAverage.New(3, CalculateExponentialMovingAverageForPreviousXPeriods(candlestickBOs, 3, lastCandlestickBO), MovingAverageType.EXPONENTIAL));
                exponentialMovingAverages.Add(MovingAverage.New(6, CalculateExponentialMovingAverageForPreviousXPeriods(candlestickBOs, 6, lastCandlestickBO), MovingAverageType.EXPONENTIAL));
                exponentialMovingAverages.Add(MovingAverage.New(7, CalculateExponentialMovingAverageForPreviousXPeriods(candlestickBOs, 7, lastCandlestickBO), MovingAverageType.EXPONENTIAL));
                exponentialMovingAverages.Add(MovingAverage.New(9, CalculateExponentialMovingAverageForPreviousXPeriods(candlestickBOs, 9, lastCandlestickBO), MovingAverageType.EXPONENTIAL));
                exponentialMovingAverages.Add(MovingAverage.New(21, CalculateExponentialMovingAverageForPreviousXPeriods(candlestickBOs, 21, lastCandlestickBO), MovingAverageType.EXPONENTIAL));
                exponentialMovingAverages.Add(MovingAverage.New(77, CalculateExponentialMovingAverageForPreviousXPeriods(candlestickBOs, 77, lastCandlestickBO), MovingAverageType.EXPONENTIAL));
                exponentialMovingAverages.Add(MovingAverage.New(230, CalculateExponentialMovingAverageForPreviousXPeriods(candlestickBOs, 230, lastCandlestickBO), MovingAverageType.EXPONENTIAL));

                var movingAverages = exponentialMovingAverages.Concat(simpleMovingAverages).ToList();

                lastCandlestickBO = CandlestickBO.New(anExchange, symbol, openDate, closeDate,
                    openPrice, closePrice, low, high, volume, bid, ask, numberOfTrades, takerBuyBaseAssetVolume, rsi, movingAverages);
                candlestickBOs.Add(lastCandlestickBO);
            }
            if(candlestickBOs.Count == 0) return new CandlestickChartBO();
            return New(aSymbol, candlestickBOs, aPrecision, anInterval);
        }

        private static double CalculateSimpleMovingAverageForPreviousXPeriods(List<CandlestickBO> someCandlestickBOs, int anAmountOfPeriods) {
            if (someCandlestickBOs.Count <= anAmountOfPeriods) return 0;
            var index = someCandlestickBOs.Count - 1;
            var sum = (double)0m;
            for(int i = 0; i<anAmountOfPeriods; i++) {
                sum += someCandlestickBOs[index - i].Close;
            }
            return sum/anAmountOfPeriods;
        }

        private static double CalculateExponentialMovingAverageForPreviousXPeriods(List<CandlestickBO> someCandlestickBOs, int anAmountOfPeriods, CandlestickBO aLastCandlestickBO) {
            if (someCandlestickBOs.Count <= anAmountOfPeriods) return 0;
            if (aLastCandlestickBO == null) return CalculateSimpleMovingAverageForPreviousXPeriods(someCandlestickBOs, anAmountOfPeriods);
            double multiplier = 2.ToDouble() / (anAmountOfPeriods.ToDouble() + 1.ToDouble());
            var closingPrice = someCandlestickBOs[someCandlestickBOs.Count - 1].Close;
            return closingPrice * multiplier + aLastCandlestickBO.MovingAverageByPeriodAndType(anAmountOfPeriods, MovingAverageType.EXPONENTIAL).Value * (1 - multiplier);
        }

        public bool ValidChart() {
            var currentDateTime = DateTime.Now.ToUniversalTime();
            if ((currentDateTime - Candlesticks[Candlesticks.Count - 1].DateTimeClose).Minutes > Interval) return false;
            for (var i = 0; i < Candlesticks.Count-1; i++) {
                if ((Candlesticks[i + 1].DateTimeOpen - Candlesticks[i].DateTimeOpen).Minutes != Interval) return false;
            }
            return true;
        }

        private List<CandlestickBO> BuildHeikenAshiFromTraditional(List<CandlestickBO> someCandlesticks) {
            if (someCandlesticks.Count == 0) return new List<CandlestickBO>();
            var heikenAshiCandles = new List<CandlestickBO>();
            for (int i = 1; i < someCandlesticks.Count; i++) {
                var previousCandlestick = someCandlesticks[i - 1];
                var currentCandlestick = someCandlesticks[i];
                var open = (previousCandlestick.Open + previousCandlestick.Close) / 2;
                var close = (currentCandlestick.Open + currentCandlestick.Close + currentCandlestick.Low + currentCandlestick.High) / 4;
                var high = currentCandlestick.High;
                var low = currentCandlestick.Low;
                var candlestickToAdd = (CandlestickBO)currentCandlestick.Clone();
                candlestickToAdd.Open = open;   
                candlestickToAdd.Close = close; 
                candlestickToAdd.Low = low;
                candlestickToAdd.High = high;
                heikenAshiCandles.Add(candlestickToAdd);
            }
            return heikenAshiCandles;
        }

        public override void Save() {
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