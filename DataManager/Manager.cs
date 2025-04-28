
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using BusinessObjects;
using DataAccessObjects;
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

        private static readonly List<string> _symbols = new List<string>
        {
            "AAPL", "ABNB", "ADBE", "AMD", "AMZN", "BABA", "BAC", "BA", "CMCSA", "COIN",
            "CRM", "CSCO", "DIS", "ETSY", "F", "FISV", "GE", "GILD", "GM", "GOOGL",
            "HOOD", "IBM", "INTC", "JPM", "KO", "MA", "MRK", "MRNA", "MSFT", "MU",
            "NFLX", "NVDA", "ORCL", "PEP", "PFE", "PINS", "PLTR", "PYPL", "QCOM", "ROKU",
            "SBUX", "SHOP", "SQ", "T", "TGT", "TXN", "UBER", "VRT", "VZ", "WFC", "WMT", "ZM"
        };

        private static async Task GetData() {
            var exchanges = new List<Exchange>();
            var candlestickDao = new CandlestickDAO();
            await InitializeExchanges(exchanges, BASESYMBOL);
            while (true) {
                var currDate = DateTime.Now;
                //if (currDate.Second != 0) {
                //    ThreadingUtil.WaitXMinutes(5);
                //    continue;
                //}
                Console.WriteLine("Starting Getting Data");
                try {
                    foreach (var exchange in exchanges) {
                        var tradingPairBOs = TradingPairBO.GetByExchange(exchange.Name);
                        tradingPairBOs = tradingPairBOs.FindAll(each=>_symbols.Contains(each.Symbol));
                        List<Trader.Models.Stock> stocks = new List<Trader.Models.Stock>();
                        List<Trader.Models.Stock> currentStocks = null;
                        Stopwatch sw = new Stopwatch();
                        sw.Start();
                        var count = 0;
                        List<string> symbols = new List<string>();
                        foreach (var tradingPairBO in tradingPairBOs) {
                            symbols.Add(tradingPairBO.Symbol);
                            count++;
                            if (count == 200) {
                                currentStocks = await exchange.GetSymbolPrices(symbols, currDate);
                                stocks.AddRange(currentStocks);
                                count = 0;
                                symbols.Clear();
                            }
                        }
                        currentStocks = await exchange.GetSymbolPrices(symbols, currDate);
                        stocks.AddRange(currentStocks);

                        var candlesticks = new List<CandlestickBO>();
                        for (int i = 0; i < stocks.Count; i++) {
                            candlesticks.Add(CandlestickBO.New(exchange.Name, stocks[i].Symbol, stocks[i].Time, stocks[i].Time.AddMinutes(1), stocks[i].OpenPrice.ToDouble(), stocks[i].ClosePrice.ToDouble(),
                                stocks[i].Low.ToDouble(), stocks[i].High.ToDouble(), stocks[i].Volume.ToDouble(), stocks[i].Bid.ToDouble(), stocks[i].Ask.ToDouble(), 0, 0));
                        }
                        foreach (var candlestickBO in candlesticks) {
                            var candlesticksToUpdate = candlestickDao.GetTopX(1, candlestickBO.Symbol);
                            if (candlesticksToUpdate.Count > 0) {
                                var candlestickToToUpdate = candlesticksToUpdate[0];
                                candlestickToToUpdate.Closing = candlestickBO.Open;
                                candlestickDao.Update(candlestickToToUpdate);
                                //var candlestickToUpdate = CandlestickBO.New(exchange.Name, candlestickToToUpdate.Symbol, candlestickToToUpdate.DateTimeOpen, candlestickToToUpdate.DateTimeClose, candlestickToToUpdate.Opening, candlestickToToUpdate.Closing,
                                //    candlestickToToUpdate.Low, candlestickToToUpdate.High, candlestickToToUpdate.Volume, candlestickToToUpdate.Bid, candlestickToToUpdate.Ask, 0, 0);
                                //candlestickToUpdate.Close = candlestickBO.Open;
                                //candlestickToUpdate.Update();
                            }
                            candlestickBO.Save();
                        }

                        sw.Stop();
                        Console.WriteLine($"total seconds = {sw.Elapsed.TotalSeconds}");
                    }
                    Console.WriteLine("Ending Getting Data");
                    ThreadingUtil.WaitXMinutes(1);
                }
                catch (Exception ex) {
                    Console.WriteLine($"{ex.Message} + {ex.StackTrace}");
                }
            }
        }

        private static async Task InitializeExchanges(List<Exchange> someExchanges, string aSymbol) => someExchanges.Add(await Trader.Exchanges.CharlesSchwab.AuthenticateNew(ADMINUSERNAME));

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
