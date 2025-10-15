using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BusinessObjects;
using Trader.Exchanges;
using Trader.Models;
using Trader.Static.Actions;
using Trader.Storage;
using Trader.Utils;
using Utilities;
using Action = Trader.Models.Action;
using System.IO;
using Trader.Static;

namespace Trader.Strategies {
    public abstract class Strategy {
        protected virtual bool TEST_MODE { get; set; } = true;
        protected virtual double TAKE_PROFIT_PERCENT { get; set; } = 0;
        protected virtual double STOP_LOSS_PERCENT { get; set; } = 0;
        protected virtual string GetClassName() => "";
        public bool IsPaper { get; set; }

        public virtual Task Start(string aSymbol) {
            throw new NotImplementedException();
        }

        public virtual Task Start(string aUsername, string aSymbol) {
            throw new NotImplementedException();
        }

        protected static async Task PopulateCoins(List<Coin> someCoins, List<Exchange> someExchanges) {
            foreach (var exchange in someExchanges) {
                var coins = await exchange.GetCoins();
                someCoins.AddRange(coins);
            }
        }

        protected static Action StoreAction(Guid aWorkflowId, string anActionType, string aStatus, string aStrategy) {
            var action = new Action {
                WorkflowId = aWorkflowId,
                Type = anActionType,
                Status = aStatus,
                Strategy = aStrategy
            };
            SqlHelper.Insert(action);
            return action;
        }

        protected virtual async void Process(string aUsername, string aSymbol) {
            var exchanges = new List<Exchange>();
            await InitializeExchanges(exchanges, aUsername, aSymbol);
            foreach (var exchange in exchanges) {
                var tradeAmount = GetTradeAmount();//await exchange.GetCurrentBalance(aSymbol)/40;
                var tradingPairBOs = TradingPairBO.GetByExchange(exchange.Name);
                var candlestickCharts = new List<CandlestickChartBO>();

                foreach (var tradingPairBO in tradingPairBOs) {
                    var candleStickChart = CandlestickChartBO.GetByExchangeSymbol(exchange.Name, tradingPairBO.Symbol, tradingPairBO.Precision, GetCandlestickInterval(), Trader.Static.CandlestickDuration.DAY);
                    candlestickCharts.Add(candleStickChart);
                }
                var openTrades = TradeBO.GetByExchangeStatus(exchange.Name, Status.OPEN);
                await MakeTrades(candlestickCharts, openTrades, exchange, tradeAmount.ToInteger(), aSymbol);
                await CloseTrades(candlestickCharts, openTrades, exchange, aSymbol);
            }
        }

        protected virtual async Task InitializeExchanges(List<Exchange> someExchanges, string aUsername, string aSymbol) { }
        protected virtual double GetTradeAmount() => 0;
        protected virtual int GetCandlestickInterval() => 0;
        protected virtual async Task MakeTrades(List<CandlestickChartBO> someCandleStickCharts, List<TradeBO> someOpenTrades, Exchange anExchange, decimal aTradeAmount, string aCoreSymbol) {
            Console.WriteLine($"Looking for trades on the {anExchange.Name} exchange using {GetClassName()} strategy");

            //var lines = File.ReadAllLines("C:\\Users\\33Inf\\Downloads\\NYSE.txt");
            //var count = 0;
            //var symbolList = new List<string>();
            //foreach(var line in lines) {
            //    count++;
            //    var symbol = line.Split('\t')[0];
            //    symbolList.Add(symbol);
            //    if (count >= 100) {
            //        var stocks = await anExchange.GetSymbolPrices(symbolList);
            //        System.Threading.Thread.Sleep(1000);
            //        foreach (var stock in stocks) {
            //            if (stock.Price >= 10 && stock.Price <= 100) {
            //                var tradingPairBO = TradingPairBO.New(anExchange.Name, stock.Symbol);
            //                Console.WriteLine($"Adding {stock.Symbol} at {stock.Price}");
            //                tradingPairBO.Save();
            //            }
            //        }
            //        count = 0;
            //        symbolList.Clear();
            //    }
            //}
            foreach (var candlestickChart in someCandleStickCharts) {
                var openTrade = someOpenTrades.Find(eachOpenTrade => eachOpenTrade.Symbol == candlestickChart.Symbol);
                if (openTrade != null || candlestickChart.Symbol == null) continue;
                var currentPrice = await anExchange.GetSymbolPrice(candlestickChart.Symbol, GetCandlestickInterval());
                if (currentPrice == 0) continue;
                if (!Buy(candlestickChart)) continue;
                var candlestickLength = candlestickChart.Candlesticks.Count;
                var currentCandlestick = candlestickChart.Candlesticks[^1];
                bool success = false;
                var shares = 0;
                if (anExchange.IsCrypto) {
                    var fromToCurrency = CurrencyUtil.ParseFromToCurrency(aCoreSymbol, candlestickChart.Symbol);
                    success = await anExchange.Convert(fromToCurrency.FromCurrency, fromToCurrency.ToCurrency, aTradeAmount, Guid.Empty, true, TEST_MODE, candlestickChart.Precision);
                } else {
                    shares = (aTradeAmount / currentPrice).ToInteger();
                    success = await anExchange.Convert(candlestickChart.Symbol, null, shares, Guid.Empty, true, TEST_MODE, candlestickChart.Precision);
                }
                if (!success) continue;
                var takeProfit = currentPrice.ToDouble() * TAKE_PROFIT_PERCENT / 100 + currentPrice.ToDouble();
                var stopLoss = currentPrice.ToDouble() - currentPrice.ToDouble() * STOP_LOSS_PERCENT / 100;

                var trade = TradeBO.New(anExchange.Name, candlestickChart.Symbol, stopLoss, takeProfit, currentPrice.ToDouble(), 0, Status.OPEN, aCoreSymbol,
                    currentCandlestick.Volume, candlestickChart.Volume, currentCandlestick.High, candlestickChart.High, currentCandlestick.Low, candlestickChart.Low, currentCandlestick.Bid,
                    currentCandlestick.Ask, candlestickChart.PercentRange, currentCandlestick.TakerBuyBaseAssetVolume, currentCandlestick.Rsi, shares, DateTime.Now, 0, 0, "", 0);
                trade.Save();
                Console.WriteLine($"Successful trade for {candlestickChart.Symbol} with support line of {candlestickChart.SupportLine} and resistance line of {candlestickChart.ResistanceLine} with price of {currentPrice}");
            }
        }
        protected virtual bool Buy(CandlestickChartBO aCandlestickChart) { return false; }
        protected virtual bool Sell(CandlestickChartBO aCandlestickChart, double aCurrentPrice, TradeBO aTrade) { return false; }
        protected virtual async Task CloseTrades(List<CandlestickChartBO> someCandleStickCharts, List<TradeBO> someOpenTrades, Exchange anExchange, string aCoreSymbol) {
            foreach (var trade in someOpenTrades) {
                var associatedCandlestickChart = someCandleStickCharts.Find(eachCandlestickChart => eachCandlestickChart.Symbol == trade.Symbol);
                if (associatedCandlestickChart == null || associatedCandlestickChart.Candlesticks.Count == 0) continue;
                var currentPrice = await anExchange.GetSymbolPrice(trade.Symbol, GetCandlestickInterval());
                if (Sell(associatedCandlestickChart, currentPrice.ToDouble(), trade)) {
                    var fromToCurrency = CurrencyUtil.ParseFromToCurrency(aCoreSymbol, associatedCandlestickChart.Symbol);
                    var success = await anExchange.Convert(fromToCurrency.FromCurrency, fromToCurrency.ToCurrency, 0, Guid.Empty, false, TEST_MODE, associatedCandlestickChart.Precision);
                    if (!success && !TEST_MODE) continue;
                    var currentBalance = 0m;
                    if (!TEST_MODE) {
                        currentBalance = await anExchange.GetCurrentBalance(aCoreSymbol);
                    }
                    trade.Balance = currentBalance.ToDouble();
                    trade.SellPrice = currentPrice.ToDouble();
                    trade.DateClosed = DateTime.Now;
                    var tradeAmount = GetTradeAmount();
                    var shares = tradeAmount / trade.PurchasePrice;
                    var profit = (shares * trade.SellPrice) - tradeAmount;
                    if (profit == (-1 * tradeAmount)) profit = 0;
                    trade.Profit = profit - GetTradingFee(tradeAmount);
                    trade.UpdateStatus(Status.OPEN, Status.COMPLETED);
                    Console.WriteLine($"After closing {trade.Symbol} at price of {currentPrice} with remaining {aCoreSymbol} balance = {currentBalance}");
                }
            }
        }
        protected double GetTradingFee(double aTradeAmount) => aTradeAmount * .001 * 2;
    }
}