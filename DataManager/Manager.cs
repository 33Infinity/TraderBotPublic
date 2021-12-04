
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BusinessObjects;
using Trader.Exchanges;
using Utilities;

namespace DataManager {
    public class Manager {
        private const string BASESYMBOL = "USD";
        private static void Main(string[] args) {
            FillInGaps();
            CleanUpHistoricalData();
            ThreadingUtil.WaitXMinutes(30);
        }

        private static async void FillInGaps() {
            var exchanges = new List<Exchange>();
            await InitializeExchanges(exchanges, BASESYMBOL);
            foreach (var exchange in exchanges) {
                var missingCandlestickData = new List<MissingCandlestickData>();
                var tradingPairBOs = TradingPairBO.GetByExchange(exchange.Name);
                foreach (var tradingPairBO in tradingPairBOs) {
                    var candlestickBOs = CandlestickBO.GetByExchangeSymbol(exchange.Name, tradingPairBO.Symbol);
                    if (candlestickBOs.Count > 0) {
                        for (int i = 0; i < candlestickBOs.Count-1; i++) {
                            var currentTime = candlestickBOs[i].DateTimeOpen;
                            var nextTime = candlestickBOs[i + 1].DateTimeOpen;
                            var duration = nextTime - currentTime;
                            if(duration.TotalSeconds > 60) {
                                missingCandlestickData.Add(MissingCandlestickData.New(exchange.Name, tradingPairBO.Symbol, currentTime.AddMinutes(1)));
                            }
                        }
                    }
                }
                FillInGaps(missingCandlestickData);
            }
        }

        private static async void FillInGaps(List<MissingCandlestickData> someMissingCandlestickData) {
            if (someMissingCandlestickData.Count == 0) return;
            //var candlestickRequest = new GetKlinesCandlesticksRequest {
            //    Symbol = potentialBottomReversalTrade.Symbol,
            //    Interval = KlineInterval.FiveMinutes,

            //};
            //var apiCandleStickData = await Client.GetKlinesCandlesticks(candlestickRequest);
            //apiCandleStickData.Remove(apiCandleStickData[^1]);
        }

        private static async void CleanUpHistoricalData() {

        }

        private static async Task InitializeExchanges(List<Exchange> someExchanges, string aSymbol) => someExchanges.Add(await Binance.AuthenticateNew(aSymbol));

        private class MissingCandlestickData {
            public string Exchange { get; set; }
            public string Symbol { get; set; }
            public DateTime Datetime { get; set; }
            public static MissingCandlestickData New(string anExchange, string aSymbol, DateTime aDatetime) => new MissingCandlestickData(anExchange, aSymbol, aDatetime);
            private MissingCandlestickData(string anExchange, string aSymbol, DateTime aDatetime) {
                Exchange = anExchange;
                Symbol = aSymbol;
                Datetime = aDatetime;
            }
        }
    }
}
