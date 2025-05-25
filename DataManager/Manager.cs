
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

        private static Dictionary<string, double> _lastVolume = new();
        private static Dictionary<string, double> _lastClose = new();

        private static async Task GetData() {
            var exchanges = new List<Exchange>();
            var candlestickDao = new CandlestickDAO();
            await InitializeExchanges(exchanges, BASESYMBOL);

            while (true) {
                var currDate = DateTime.Now;
                Console.WriteLine("Starting Getting Data");

                try {
                    foreach (var exchange in exchanges) {
                        await exchange.Stream();
                        //var tradingPairBOs = TradingPairBO.GetByExchange(exchange.Name)
                        //                                  .FindAll(each => _symbols.Contains(each.Symbol));

                        //var stocks = new List<Trader.Models.Stock>();
                        //var symbols = new List<string>();
                        //var count = 0;

                        //foreach (var tradingPair in tradingPairBOs) {
                        //    symbols.Add(tradingPair.Symbol);
                        //    count++;
                        //    if (count == 200) {
                        //        stocks.AddRange(await exchange.GetSymbolPrices(symbols, currDate));
                        //        count = 0;
                        //        symbols.Clear();
                        //    }
                        //}
                        //if (symbols.Any()) {
                        //    stocks.AddRange(await exchange.GetSymbolPrices(symbols, currDate));
                        //}

                        //var candlesticks = new List<CandlestickBO>();
                        //foreach (var stock in stocks) {
                        //    double open = _lastClose.TryGetValue(stock.Symbol, out var prevClose) ? prevClose : stock.OpenPrice.ToDouble();
                        //    double close = stock.OpenPrice.ToDouble();
                        //    _lastClose[stock.Symbol] = close;

                        //    double currentTotalVolume = stock.Volume.ToDouble();
                        //    double lastTotalVolume = _lastVolume.TryGetValue(stock.Symbol, out var v) ? v : currentTotalVolume;
                        //    double minuteVolume = Math.Max(currentTotalVolume - lastTotalVolume, 0); // prevent negatives
                        //    _lastVolume[stock.Symbol] = currentTotalVolume;

                        //    var candle = CandlestickBO.New(
                        //        exchange.Name,
                        //        stock.Symbol,
                        //        stock.Time,
                        //        stock.Time.AddMinutes(1),
                        //        open,
                        //        close,
                        //        stock.Low.ToDouble(),
                        //        stock.High.ToDouble(),
                        //        minuteVolume,
                        //        stock.Bid.ToDouble(),
                        //        stock.Ask.ToDouble(),
                        //        0,
                        //        0
                        //    );

                        //    candlesticks.Add(candle);
                        //}

                        //foreach (var candle in candlesticks) {
                        //    candle.Save(); // Only inserts, no updates
                        //}

                        //Console.WriteLine($"Collected {candlesticks.Count} candles at {currDate:t}");
                    }

                    Console.WriteLine("Ending Getting Data");
                    ThreadingUtil.WaitXMinutes(1);
                }
                catch (Exception ex) {
                    Console.WriteLine($"[ERROR] {ex.Message} + {ex.StackTrace}");
                }
            }
        }

        //private static async Task InitializeExchanges(List<Exchange> someExchanges, string aSymbol) => someExchanges.Add(await Trader.Exchanges.CharlesSchwab.AuthenticateNew(ADMINUSERNAME));
        private static async Task InitializeExchanges(List<Exchange> someExchanges, string aSymbol) => someExchanges.Add(await Trader.Exchanges.AlpacaExchange.AuthenticateNew(ADMINUSERNAME));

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
