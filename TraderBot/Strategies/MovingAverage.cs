using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Trader.Exchanges;
using Trader.Static.Actions;
using Trader.Utils;
using Utilities;
using BusinessObjects;

namespace Trader.Strategies {
    public class MovingAverage : Strategy {
        private const bool TEST_MODE = true;
        private const int CANDLESTICK_INTERVAL = Static.CandlestickInterval.ONEMINUTE;
        private const double TAKE_PROFIT_PERCENT = 10;
        private const double STOP_LOSS_PERCENT = 5;

        public override Task Start(string aUsername, string aSymbol) {
            while (true) {
                try {
                    Process(aUsername, aSymbol);
                    ThreadingUtil.WaitXSeconds(30);
                }
                catch (Exception ex) {
                    Console.WriteLine(ex.Message);
                    ThreadingUtil.WaitXSeconds(5);
                    Start(aUsername, aSymbol);
                    //dont give a fuck keep pushing
                }
            }
        }

        protected override double GetTradeAmount() => (double)50;//await exchange.GetCurrentBalance(aSymbol)/40;
        protected override int GetCandlestickInterval() => CANDLESTICK_INTERVAL;

        protected override async Task MakeTrades(List<CandlestickChartBO> someCandlestickCharts, List<TradeBO> someOpenTrades, Exchange anExchange, decimal aTradeAmount, string aCoreSymbol) {
            Console.WriteLine($"Looking for trades on the {anExchange.Name} exchange using moving average strategy");
            foreach (var candlestickChart in someCandlestickCharts) {
                var openTrade = someOpenTrades.Find(eachOpenTrade => eachOpenTrade.Symbol == candlestickChart.Symbol);
                if (openTrade != null) continue;
                var currentPrice = await anExchange.GetSymbolPrice(candlestickChart.Symbol);
                if (currentPrice > aTradeAmount || currentPrice == 0) continue;
                if (!Buy(candlestickChart)) continue;
                var candlestickLength = candlestickChart.Candlesticks.Count;
                var currentCandlestick = candlestickChart.Candlesticks[^1];
                var fromToCurrency = CurrencyUtil.ParseFromToCurrency(aCoreSymbol, candlestickChart.Symbol);
                var success = await anExchange.Convert(fromToCurrency.FromCurrency, fromToCurrency.ToCurrency, aTradeAmount, Guid.Empty, true, TEST_MODE, candlestickChart.Precision);
                if (!success) continue;
                var takeProfit = currentPrice.ToDouble() * TAKE_PROFIT_PERCENT/100 + currentPrice.ToDouble();
                var stopLoss = currentPrice.ToDouble() - currentPrice.ToDouble() * STOP_LOSS_PERCENT / 100;
                var trade = TradeBO.New(anExchange.Name, candlestickChart.Symbol, stopLoss, takeProfit, currentPrice.ToDouble(), 0, Status.OPEN, aCoreSymbol,
                    currentCandlestick.Volume, candlestickChart.Volume, currentCandlestick.High, candlestickChart.High, currentCandlestick.Low, candlestickChart.Low, currentCandlestick.Bid,
                    currentCandlestick.Ask, candlestickChart.PercentRange);
                trade.Save();
                Console.WriteLine($"Successful trade for {candlestickChart.Symbol} with support line of {candlestickChart.SupportLine} and resistance line of {candlestickChart.ResistanceLine} with price of {currentPrice}");
            }
        }

        protected override async Task CloseTrades(List<CandlestickChartBO> someCandlestickCharts, List<TradeBO> someOpenTrades, Exchange anExchange, string aCoreSymbol) {
            foreach (var trade in someOpenTrades) {
                var associatedCandlestickChart = someCandlestickCharts.Find(eachCandlestickChart => eachCandlestickChart.Symbol == trade.Symbol);
                if (associatedCandlestickChart == null || associatedCandlestickChart.Candlesticks.Count == 0) continue;
                var currentPrice = await anExchange.GetSymbolPrice(trade.Symbol);
                if (Sell(associatedCandlestickChart, currentPrice.ToDouble(), trade)) {
                    var fromToCurrency = CurrencyUtil.ParseFromToCurrency(aCoreSymbol, associatedCandlestickChart.Symbol);
                    var success = await anExchange.Convert(fromToCurrency.FromCurrency, fromToCurrency.ToCurrency, 0, Guid.Empty, false, TEST_MODE, associatedCandlestickChart.Precision);
                    if (!success && !TEST_MODE) continue;
                    var currentBalance = 0m;
                    if(!TEST_MODE) {
                        currentBalance = await anExchange.GetCurrentBalance(aCoreSymbol);
                    }
                    trade.Balance = currentBalance.ToDouble();
                    trade.SellPrice = currentPrice.ToDouble();
                    trade.DateClosed = DateTime.Now;
                    var tradeAmount = GetTradeAmount();
                    //var profit = (tradeAmount / trade.PurchasePrice * trade.SellPrice) - tradeAmount;
                    var shares = tradeAmount / trade.PurchasePrice;
                    var profit = (shares * trade.SellPrice) - tradeAmount;
                    if(profit == (-1*tradeAmount)) profit = 0;
                    trade.Profit = profit;
                    trade.UpdateStatus(Status.OPEN, Status.COMPLETED);
                    Console.WriteLine($"After closing {trade.Symbol} at price of {currentPrice} with remaining {aCoreSymbol} balance = {currentBalance}");
                }
            }
        }

        private bool Buy(CandlestickChartBO aCandlestickChart) {
            if (!aCandlestickChart.ValidChart()) return false;
            var candlestickLength = aCandlestickChart.Candlesticks.Count;
            if (candlestickLength <= 14) return false;
            var currentCandlestick = aCandlestickChart.Candlesticks[^1];
            var previousCandlestick = aCandlestickChart.Candlesticks[^2];
            if (currentCandlestick.MovingAverageByPeriod(7).Value <= currentCandlestick.MovingAverageByPeriod(21).Value) return false;
            if (currentCandlestick.MovingAverageByPeriod(7).Value <= currentCandlestick.MovingAverageByPeriod(77).Value) return false;
            if (currentCandlestick.MovingAverageByPeriod(7).Value <= currentCandlestick.MovingAverageByPeriod(230).Value) return false;
            if (currentCandlestick.MovingAverageByPeriod(21).Value <= currentCandlestick.MovingAverageByPeriod(77).Value) return false;
            if (currentCandlestick.MovingAverageByPeriod(7).Value <= previousCandlestick.MovingAverageByPeriod(7).Value) return false;
            if(currentCandlestick.MovingAverageByPeriod(21).Value <= previousCandlestick.MovingAverageByPeriod(21).Value) return false;
            //var volumeThreshold = aCandlestickChart.AverageVolume;
            //if (currentCandlestick.Volume < volumeThreshold) return false;
            //var distanceToSupport = Math.Abs(currentCandlestick.Close - aCandlestickChart.SupportLine);
            //var distanceToResistance = Math.Abs(currentCandlestick.Close - aCandlestickChart.ResistanceLine);
            //if (distanceToSupport > distanceToResistance) return false;
            //var bidAskDifference = currentCandlestick.Ask - currentCandlestick.Bid;
            return true;
        }

        private bool Sell(CandlestickChartBO aCandlestickChart, double aCurrentPrice, TradeBO aTrade) {
            if (aCurrentPrice > aTrade.TakeProfit) return true;
            if (aCurrentPrice < aTrade.StopLoss) return true;
            var currentCandlestick = aCandlestickChart.Candlesticks[^1];
            var previousCandlestick = aCandlestickChart.Candlesticks[^2];
            if (currentCandlestick.MovingAverageByPeriod(7).Value < currentCandlestick.MovingAverageByPeriod(21).Value) return true;
            return false;
        }

        protected override async Task InitializeExchanges(List<Exchange> someExchanges, string aUsername, string aSymbol) => someExchanges.Add(await Binance.AuthenticateNew(aUsername, aSymbol));
    }
}
