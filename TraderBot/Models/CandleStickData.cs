using System.Collections.Generic;
using BinanceExchange.API.Websockets;

namespace Trader.Models {
    public class CandleStickData : Model {
        public string Symbol { get; set; }
        public List<CandleStick> CandleSticks { get; set; }
        public int Precision { get; set; } = 0;
        public decimal Rsi { get; set; }
        public decimal AverageVolume { get; set; }
        public decimal Vwap { get; set; }



        private CandleStickData(string aSymbol, List<CandleStick> someCandleSticks, int aPrecision, decimal anRsi, decimal aAverageVolume, decimal aVwap) {
            Symbol = aSymbol;
            CandleSticks = someCandleSticks;
            Precision = aPrecision;
            Rsi = anRsi;
            AverageVolume = aAverageVolume;
            Vwap = aVwap;
        }



        public static CandleStickData New(string aSymbol, List<CandleStick> someCandleSticks, int aPrecision) {
            var gainCounter = 0;
            var lossCounter = 0;
            var totalGain = 0m;
            var totalLoss = 0m;
            var totalVolume = 0m;
            var totalPriceAndVolume = 0m;
            foreach (var candleStick in someCandleSticks) {
                totalVolume += candleStick.Volume;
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
            if(totalLoss == 0 || totalGain == 0 || lossCounter == 0 || gainCounter == 0) return new CandleStickData(aSymbol, someCandleSticks, aPrecision, decimal.MaxValue, 0, 0);
            var averageGain = totalGain / 500;
            var averageLoss = totalLoss / 500;
            var rs = averageGain / averageLoss;
            var rsi = 100 - (100 / (1 + rs));
            var vwap = totalPriceAndVolume / totalVolume;
            return new CandleStickData(aSymbol, someCandleSticks, aPrecision, rsi, totalVolume/someCandleSticks.Count, vwap);
        }
    }
}