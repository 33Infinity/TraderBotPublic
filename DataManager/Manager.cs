
using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using BinanceExchange.API.Client;
using BusinessObjects;
using Trader.Exchanges;
using Utilities;

namespace DataManager {
    public class Manager {
        private const string BASESYMBOL = "USD";
        private const string ADMINUSERNAME = "ADMIN";
        private static void Main(string[] args) {
            //var lines = File.ReadAllLines("C:\\Users\\33Inf\\OneDrive\\Desktop\\tempdata.txt");
            //var sql = "";
            //foreach (var line in lines) {
            //    var arr = line.Split(' ');
            //    sql += $"update [Trader].[dbo].[TradingPair] set precision = {arr[2]} where symbol = '{arr[0]}';{System.Environment.NewLine}";
            //}
            //Console.WriteLine(sql);
            FillInGaps();
            CleanUpHistoricalData();
            ThreadingUtil.WaitXMinutes(30);
        }

        private static async void FillInGaps() {
            var exchanges = new List<Exchange>();
            await InitializeExchanges(exchanges, BASESYMBOL);
            foreach (var exchange in exchanges) {
                var tradingPairBOs = TradingPairBO.GetByExchange(exchange.Name);
                foreach (var tradingPairBO in tradingPairBOs) {
                    var missingCandlestickData = new List<MissingCandlestickData>();
                    var candlestickChart = CandlestickChartBO.GetByExchangeSymbol(exchange.Name, tradingPairBO.Symbol, tradingPairBO.Precision);
                    if (candlestickChart.Candlesticks.Count > 0) {
                        for (int i = 0; i < candlestickChart.Candlesticks.Count-1; i++) {
                            var currentTime = candlestickChart.Candlesticks[i].DateTimeOpen;
                            var nextTime = candlestickChart.Candlesticks[i + 1].DateTimeOpen;
                            var duration = nextTime - currentTime;
                            if(duration.TotalSeconds > 60) {
                                missingCandlestickData.Add(MissingCandlestickData.New(exchange.Name, tradingPairBO.Symbol, currentTime.AddMinutes(1)));
                            }
                        }
                    }
                    FillInGaps(exchange, missingCandlestickData, tradingPairBO);
                }
            }
        }

        private static async void FillInGaps(Exchange anExchange, List<MissingCandlestickData> someMissingCandlestickData, TradingPairBO aTradingPair) {
            if (someMissingCandlestickData.Count == 0) return;
            var startTime = someMissingCandlestickData[0].Datetime;

            foreach (var candlestick in someMissingCandlestickData) {

            }
            //var candlestickRequest = new GetKlinesCandlesticksRequest {
            //    Symbol = potentialBottomReversalTrade.Symbol,
            //    Interval = KlineInterval.FiveMinutes,

            //};
            //var apiCandleStickData = await Client.GetKlinesCandlesticks(candlestickRequest);
            //apiCandleStickData.Remove(apiCandleStickData[^1]);
        }
 

        private static async void CleanUpHistoricalData() {
            var exchanges = new List<Exchange>();
            await InitializeExchanges(exchanges, BASESYMBOL);
            var thresholdDate = DateTime.Now.AddDays(-7);
            foreach (var exchange in exchanges) {
                CandlestickBO.DeletePriorToDateByExchange(exchange.Name, thresholdDate);   
            }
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
