
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using BusinessObjects;
using Newtonsoft.Json;
using Trader.Exchanges;
using Trader.Models.BTCAlpha;
using Trader.Utils;
using Utilities;

namespace DataManager {
    public class Manager {
        private const string BASESYMBOL = "USD";
        private const string ADMINUSERNAME = "ADMIN";
        //private const bool Stocks

        private static void Main(string[] args) {
            GetData();
            while (true) {
                FillInGaps();
                CleanUpHistoricalData();
                ThreadingUtil.WaitXMinutes(30);
            }
        }

        private static async void FillInGaps() {
            //Crypto implementation
            //Console.WriteLine("Starting Filling in gaps");
            //var exchanges = new List<Exchange>();
            //await InitializeExchanges(exchanges, BASESYMBOL);
            //foreach (var exchange in exchanges) {
            //    var tradingPairBOs = TradingPairBO.GetByExchange(exchange.Name);
            //    foreach (var tradingPairBO in tradingPairBOs) {
            //        var missingCandlestickData = new List<MissingCandlestickData>();
            //        var candlestickChart = CandlestickChartBO.GetByExchangeSymbol(exchange.Name, tradingPairBO.Symbol, tradingPairBO.Precision, Trader.Static.CandlestickInterval.ONEMINUTE, Trader.Static.CandlestickDuration.WEEK);
            //        if (candlestickChart.Candlesticks == null || candlestickChart.Candlesticks.Count == 0) continue;
            //        for (int i = 0; i < candlestickChart.Candlesticks.Count-1; i++) {
            //            var currentTime = candlestickChart.Candlesticks[i].DateTimeOpen;
            //            var nextTime = candlestickChart.Candlesticks[i + 1].DateTimeOpen;
            //            var duration = nextTime - currentTime;
            //            if(duration.TotalMinutes > 1) {
            //                for(int j = 1; j <= duration.TotalMinutes; j++) {
            //                    missingCandlestickData.Add(MissingCandlestickData.New(exchange.Name, tradingPairBO.Symbol, currentTime.AddMinutes(j)));
            //                }
            //            }
            //        }
            //        FillInGaps(exchange, missingCandlestickData, tradingPairBO);
            //    }
            //}
            //Console.WriteLine("Ending Filling in gaps");
        }

        private static async void FillInGaps(Exchange anExchange, List<MissingCandlestickData> someMissingCandlestickData, TradingPairBO aTradingPair) {
            //Crypto implementation
            //if (someMissingCandlestickData.Count == 0) return;
            //var startTime = someMissingCandlestickData[0].Datetime;
            //var exchangeCandlestickChart = await anExchange.GetCandleStickData(aTradingPair.Symbol, startTime, 1, aTradingPair.Precision);
            //foreach (var candlestick in someMissingCandlestickData) {
            //    var date1 = candlestick.Datetime;
            //    var date2 = exchangeCandlestickChart.Candlesticks[exchangeCandlestickChart.Candlesticks.Count - 1].DateTimeOpen;
            //    if (candlestick.Datetime > exchangeCandlestickChart.Candlesticks[exchangeCandlestickChart.Candlesticks.Count - 1].DateTimeOpen) {
            //        startTime = candlestick.Datetime;
            //        exchangeCandlestickChart = await anExchange.GetCandleStickData(aTradingPair.Symbol, startTime, 1, aTradingPair.Precision);
            //    }
            //    var missingCandlestick = exchangeCandlestickChart.Candlesticks.Find(eachCandlestick => eachCandlestick.DateTimeOpen == candlestick.Datetime);
            //    if (missingCandlestick != null) {
            //        var candlestickBO = CandlestickBO.New(anExchange.Name, aTradingPair.Symbol, missingCandlestick.DateTimeOpen, missingCandlestick.DateTimeClose.RoundUpToNearestXMinutes(TimeSpan.FromMinutes(1)),
            //            missingCandlestick.Open, missingCandlestick.Close, missingCandlestick.Low, missingCandlestick.High, missingCandlestick.Volume, missingCandlestick.Bid, missingCandlestick.Ask, missingCandlestick.NumberOfTrades, missingCandlestick.TakerBuyBaseAssetVolume);
            //        candlestickBO.Save();
            //    }
            //}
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

        private static async Task GetData() {
            //while (true) {
            //    var exchanges = new List<Exchange>();
            //    await InitializeExchanges(exchanges, BASESYMBOL);
            //    Stopwatch sw = new Stopwatch();
            //    sw.Start();
            //    var count = 0;
            //    List<string> symbols = new List<string>();
            //    List<Trader.Models.Stock> stocks = new List<Trader.Models.Stock>();
            //    List<Trader.Models.Stock> currentStocks = null;
            //    foreach (var exchange in exchanges) {
            //        var tradingPairBOs = TradingPairBO.GetByExchange(exchange.Name);
            //        foreach (var tradingPairBO in tradingPairBOs) {
            //            symbols.Add(tradingPairBO.Symbol);
            //            count++;
            //            if (count == 2) {
            //                currentStocks = await exchange.GetSymbolPrices(symbols);
            //                stocks.AddRange(currentStocks);
            //                count = 0;
            //                symbols.Clear();
            //            }
            //        }
            //        currentStocks = await exchange.GetSymbolPrices(symbols);
            //        stocks.AddRange(currentStocks);
            //    }
            //    sw.Stop();
            //    Console.Write($"total seconds = {sw.Elapsed.TotalSeconds}");
            //    ThreadingUtil.WaitXMinutes(1);
            //Crypto implementation
            var exchanges = new List<Exchange>();
            await InitializeExchanges(exchanges, BASESYMBOL);
            while (true) {
                var currDate = DateTime.Now;
                if(currDate.Second != 0) {
                    ThreadingUtil.WaitXSeconds(1);
                    continue;
                }
                Console.WriteLine("Starting Getting Data");
                try {
                    foreach (var exchange in exchanges) {
                        var tradingPairBOs = TradingPairBO.GetByExchange(exchange.Name);
                        List<Trader.Models.Stock> stocks = new List<Trader.Models.Stock>();
                        List<Trader.Models.Stock> currentStocks = null;
                        Stopwatch sw = new Stopwatch();
                        sw.Start();
                        var count = 0;
                        List<string> symbols = new List<string>();
                        foreach (var tradingPairBO in tradingPairBOs) {
                            //var startTime = DateTime.Now.AddMinutes(-5).ToUniversalTime();
                            symbols.Add(tradingPairBO.Symbol);
                            count++;
                            if (count == 200) {
                                currentStocks = await exchange.GetSymbolPrices(symbols, currDate);
                                stocks.AddRange(currentStocks);
                                count = 0;
                                symbols.Clear();
                            }
                            //var candlesticks = await exchange.GetCandleSticks(tradingPairBO.Symbol, startTime, 1, tradingPairBO.Precision);
                            //foreach (var candlestick in candlesticks) {
                            //    candlestick.Save();
                            //}
                        }
                        currentStocks = await exchange.GetSymbolPrices(symbols, currDate);
                        stocks.AddRange(currentStocks);

                        var candlesticks = new List<CandlestickBO>();
                        for (int i = 0; i < stocks.Count - 1; i++) { 
                            candlesticks.Add(CandlestickBO.New(exchange.Name, stocks[i].Symbol, stocks[i].Time, stocks[i].Time.AddMinutes(1), stocks[i].OpenPrice.ToDouble(), stocks[i].ClosePrice.ToDouble(),
                                stocks[i].Low.ToDouble(), stocks[i].High.ToDouble(), stocks[i].Volume.ToDouble(), stocks[i].Bid.ToDouble(), stocks[i].Ask.ToDouble(), 0, 0));
                        }
                        foreach (var candlestickBO in candlesticks) {
                            candlestickBO.Save();
                        }

                        sw.Stop();
                        Console.WriteLine($"total seconds = {sw.Elapsed.TotalSeconds}");
                    }
                    //    Console.Write($"total seconds = {sw.Elapsed.TotalSeconds}");
                    //    ThreadingUtil.WaitXMinutes(1);
                    Console.WriteLine("Ending Getting Data");
                    //ThreadingUtil.WaitXMinutes(3);
                }
                catch (Exception ex) {
                    Console.WriteLine($"{ex.Message} + {ex.StackTrace}");
                }
            }

            //}
        }

        private static async Task InitializeExchanges(List<Exchange> someExchanges, string aSymbol) => someExchanges.Add(await Trader.Exchanges.TDAmeritrade.AuthenticateNew(ADMINUSERNAME));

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
