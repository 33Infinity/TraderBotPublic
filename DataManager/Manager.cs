
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BusinessObjects;
using Newtonsoft.Json;
using Trader.Exchanges;
using Utilities;

namespace DataManager {
    public class Manager {
        private const string BASESYMBOL = "USD";
        private const string ADMINUSERNAME = "ADMIN";


        private static void Main(string[] args) {
            GetData();
            while (true) {
                FillInGaps();
                CleanUpHistoricalData();
                ThreadingUtil.WaitXMinutes(30);
            }
        }

        private static async void FillInGaps() {
            Console.WriteLine("Starting Filling in gaps");
            var exchanges = new List<Exchange>();
            await InitializeExchanges(exchanges, BASESYMBOL);
            foreach (var exchange in exchanges) {
                var tradingPairBOs = TradingPairBO.GetByExchange(exchange.Name);
                foreach (var tradingPairBO in tradingPairBOs) {
                    var missingCandlestickData = new List<MissingCandlestickData>();
                    var candlestickChart = CandlestickChartBO.GetByExchangeSymbol(exchange.Name, tradingPairBO.Symbol, tradingPairBO.Precision, Trader.Static.CandlestickInterval.ONEMINUTE, Trader.Static.CandlestickDuration.WEEK);
                    if (candlestickChart.Candlesticks == null || candlestickChart.Candlesticks.Count == 0) continue;
                    for (int i = 0; i < candlestickChart.Candlesticks.Count-1; i++) {
                        var currentTime = candlestickChart.Candlesticks[i].DateTimeOpen;
                        var nextTime = candlestickChart.Candlesticks[i + 1].DateTimeOpen;
                        var duration = nextTime - currentTime;
                        if(duration.TotalMinutes > 1) {
                            for(int j = 1; j <= duration.TotalMinutes; j++) {
                                missingCandlestickData.Add(MissingCandlestickData.New(exchange.Name, tradingPairBO.Symbol, currentTime.AddMinutes(j)));
                            }
                        }
                    }
                    FillInGaps(exchange, missingCandlestickData, tradingPairBO);
                }
            }
            Console.WriteLine("Ending Filling in gaps");
        }

        private static async void FillInGaps(Exchange anExchange, List<MissingCandlestickData> someMissingCandlestickData, TradingPairBO aTradingPair) {
            if (someMissingCandlestickData.Count == 0) return;
            var startTime = someMissingCandlestickData[0].Datetime;
            var exchangeCandlestickChart = await anExchange.GetCandleStickData(aTradingPair.Symbol, startTime, 1, aTradingPair.Precision);
            foreach (var candlestick in someMissingCandlestickData) {
                var date1 = candlestick.Datetime;
                var date2 = exchangeCandlestickChart.Candlesticks[exchangeCandlestickChart.Candlesticks.Count - 1].DateTimeOpen;
                if (candlestick.Datetime > exchangeCandlestickChart.Candlesticks[exchangeCandlestickChart.Candlesticks.Count - 1].DateTimeOpen) {
                    startTime = candlestick.Datetime;
                    exchangeCandlestickChart = await anExchange.GetCandleStickData(aTradingPair.Symbol, startTime, 1, aTradingPair.Precision);
                }
                var missingCandlestick = exchangeCandlestickChart.Candlesticks.Find(eachCandlestick => eachCandlestick.DateTimeOpen == candlestick.Datetime);
                if (missingCandlestick != null) {
                    var candlestickBO = CandlestickBO.New(anExchange.Name, aTradingPair.Symbol, missingCandlestick.DateTimeOpen, missingCandlestick.DateTimeClose.RoundUpToNearestXMinutes(TimeSpan.FromMinutes(1)),
                        missingCandlestick.Open, missingCandlestick.Close, missingCandlestick.Low, missingCandlestick.High, missingCandlestick.Volume, missingCandlestick.Bid, missingCandlestick.Ask, missingCandlestick.NumberOfTrades, missingCandlestick.TakerBuyBaseAssetVolume);
                    candlestickBO.Save();
                }
            }
        }
 

        private static async void CleanUpHistoricalData() {
            Console.WriteLine("Starting Cleaning up historical data");
            var exchanges = new List<Exchange>();
            await InitializeExchanges(exchanges, BASESYMBOL);
            var thresholdDate = DateTime.Now.AddDays(-7);
            foreach (var exchange in exchanges) {
                CandlestickBO.DeletePriorToDateByExchange(exchange.Name, thresholdDate);   
            }
            Console.WriteLine("Ending Cleaning up historical data");
        }

        private static async void GetData() {
            var exchanges = new List<Exchange>();
            await InitializeExchanges(exchanges, BASESYMBOL);
            while (true) {
                Console.WriteLine("Starting Getting Data");
                try {
                    foreach (var exchange in exchanges) {
                        var tradingPairBOs = TradingPairBO.GetByExchange(exchange.Name);
                        foreach (var tradingPairBO in tradingPairBOs) {
                            var startTime = DateTime.Now.AddMinutes(-5).ToUniversalTime();
                            var candlesticks = await exchange.GetCandleSticks(tradingPairBO.Symbol, startTime, 1, tradingPairBO.Precision);
                            foreach (var candlestick in candlesticks) {
                                var candlestickBO = CandlestickBO.New(exchange.Name, tradingPairBO.Symbol, candlestick.DateTimeOpen, candlestick.DateTimeClose,
                                    candlestick.Open, candlestick.Close, candlestick.Low, candlestick.High, candlestick.Volume, candlestick.Bid, candlestick.Ask, candlestick.NumberOfTrades, candlestick.TakerBuyBaseAssetVolume);
                                candlestickBO.Save();
                            }
                        }
                    }
                    Console.WriteLine("Ending Getting Data");
                    ThreadingUtil.WaitXMinutes(3);
                }
                catch (Exception ex) {
                    Console.WriteLine($"{ex.Message} + {ex.StackTrace}");
                }
            }
        }

        private static async Task InitializeExchanges(List<Exchange> someExchanges, string aSymbol) => someExchanges.Add(await Binance.AuthenticateNew(ADMINUSERNAME, aSymbol));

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
