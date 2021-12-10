using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Trader.Exchanges;
using Trader.Models;
using Trader.Static.Actions;
using Trader.Storage;
using Trader.Utils;
using Utilities;
using BusinessObjects;

namespace Trader.Strategies {
    public class BottomReversal : Strategy {
        private const bool TEST_MODE = false;
        public override Task Start(string aSymbol, decimal aTradeAmount) {
            while (true) {
                try {
                    Process(aSymbol, aTradeAmount);
                    ThreadingUtil.WaitXSeconds(30);
                } catch(Exception ex) {
                    Console.WriteLine(ex.Message);
                    ThreadingUtil.WaitXSeconds(5);
                    Start(aSymbol, aTradeAmount);
                    //dont give a fuck keep pushing
                }
            }
        }

        private async void Process(string aSymbol, decimal aTradeAmount) {
            var exchanges = new List<Exchange>();
            await InitializeExchanges(exchanges, aSymbol);
            foreach (var exchange in exchanges) {
                var tradingPairBOs = TradingPairBO.GetByExchange(exchange.Name);
                var candlestickCharts = new List<CandlestickChartBO>();
                foreach(var tradingPairBO in tradingPairBOs) {
                    var candleStickChart = CandlestickChartBO.GetByExchangeSymbol(exchange.Name, tradingPairBO.Symbol, tradingPairBO.Precision);
                    candlestickCharts.Add(candleStickChart);
                }
                var openTrades = SqlHelper.FindWhere<Trade>(new[] { "*" }, new[] { Clause.New("Exchange", exchange.Name, Operators.ComparisonOperators.Equal, Operators.LogicalOperators.And), Clause.New("Status", Status.OPEN, Operators.ComparisonOperators.Equal) });
                
                await MakeTrades(candlestickCharts, openTrades, exchange, aTradeAmount, aSymbol);
                await CloseTrades(candlestickCharts, openTrades, exchange, aSymbol);
            }
        }

        private async Task MakeTrades(List<CandlestickChartBO> someCandleStickCharts, List<Trade> someOpenTrades, Exchange anExchange, decimal aTradeAmount, string aCoreSymbol) {
            Console.WriteLine($"Looking for trades on the {anExchange.Name} exchange");
            foreach (var candlestickChart in someCandleStickCharts) {
                var openTrade = someOpenTrades.Find(eachOpenTrade => eachOpenTrade.Symbol == candlestickChart.Symbol);
                if (openTrade != null) continue;
                var currentPrice = await anExchange.GetSymbolPrice(candlestickChart.Symbol);
                if (!CandleStickDataMeetsCriteria(candlestickChart, currentPrice.ToDouble())) continue;
                var fromToCurrency = CurrencyUtil.ParseFromToCurrency(aCoreSymbol, candlestickChart.Symbol);
                var success = await anExchange.Convert(fromToCurrency.FromCurrency, fromToCurrency.ToCurrency, aTradeAmount, Guid.Empty, true, TEST_MODE, candlestickChart.Precision);
                if (!success) continue;
                var trade = TradeBO.New(candlestickChart.Symbol, anExchange.Name, currentPrice.ToDouble(), candlestickChart.Vwap, currentPrice.ToDouble(), 0, Status.OPEN, aCoreSymbol);
                trade.Save();
                Console.WriteLine($"Successful trade for {candlestickChart.Symbol} with rsi = {candlestickChart.Rsi} with average volume of {candlestickChart.AverageVolume} with vwap of {candlestickChart.Vwap} with price of {currentPrice}");
            }
        }

        private async Task CloseTrades(List<CandlestickChartBO> someCandleStickCharts, List<TradeBO> someOpenTrades, Exchange anExchange, string aCoreSymbol) {
            foreach (var trade in someOpenTrades) {
                var associatedCandlestickChart = someCandleStickCharts.Find(eachCandlestickChart => eachCandlestickChart.Symbol == trade.Symbol);
                if (associatedCandlestickChart == null || associatedCandlestickChart.Candlesticks.Count == 0) continue;
                var currentCandlestick = associatedCandlestickChart.Candlesticks[^1];
                var currentPrice = await anExchange.GetSymbolPrice(trade.Symbol);
                if ((currentCandlestick.Bearish && currentPrice.ToDouble() > trade.TakeProfit) || currentPrice.ToDouble()<trade.StopLoss) {
                    var fromToCurrency = CurrencyUtil.ParseFromToCurrency(aCoreSymbol, associatedCandlestickChart.Symbol);
                    var success = await anExchange.Convert(fromToCurrency.FromCurrency, fromToCurrency.ToCurrency, 0, Guid.Empty, false, TEST_MODE, associatedCandlestickChart.Precision);
                    if (!success) continue;
                    trade.Status = Status.COMPLETED;
                    var currentBalance = await anExchange.GetCurrentBalance(aCoreSymbol);
                    trade.Balance = currentBalance.ToDouble();
                    trade.SellPrice = currentPrice.ToDouble();
                    trade.DateClosed = DateTime.Now;
                    trade.Profit = trade.SellPrice - trade.PurchasePrice;
                    trade.Update();
                    Console.WriteLine($"After closing {trade.Symbol} at price of {currentPrice} with remaining {aCoreSymbol} balance = {currentBalance}");
                }
            }
        }

        private bool CandleStickDataMeetsCriteria(CandlestickChartBO aCandlestickChart, double aCurrentPrice) {
            var candlestickLength = aCandlestickChart.Candlesticks.Count;
            if (candlestickLength < 5) return false;
            var currentCandleStick = aCandlestickChart.Candlesticks[candlestickLength - 1];
            if (aCurrentPrice > aCandlestickChart.Vwap) return false;
            var volumeThreshold = aCandlestickChart.AverageVolume * 2;
            if(currentCandleStick.Volume < volumeThreshold) return false;
            if (currentCandleStick.Range == 0) return false;
            if (currentCandleStick.Bearish) return false;
            if (!currentCandleStick.Doji && currentCandleStick.OpenClosePercentOfRange <= 80) return false;
            for (var i = candlestickLength - 5; i < candlestickLength - 1; i++) {
                if (!aCandlestickChart.Candlesticks[i].Bearish) return false;
            }
            if (currentCandleStick.Doji) {
                var relativeOpen = currentCandleStick.High - currentCandleStick.Open;
                if (relativeOpen / currentCandleStick.Range * 100 > 20) return false;
            }
            return true;
        }

        private async Task InitializeExchanges(List<Exchange> someExchanges, string aSymbol) => someExchanges.Add(await Binance.AuthenticateNew(aSymbol));
    }
}