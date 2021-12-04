using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Trader.Exchanges;
using Trader.Models;
using Trader.Static.Actions;
using Trader.Storage;
using Trader.Utils;
using Utilities;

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
                var candleStickData = await exchange.GetCandleStickData(aSymbol);
                var openTrades = SqlHelper.FindWhere<Trade>(new[] { "*" }, new[] { Clause.New("Exchange", exchange.Name, Operators.ComparisonOperators.Equal, Operators.LogicalOperators.And), Clause.New("Status", Status.OPEN, Operators.ComparisonOperators.Equal) });
                await MakeTrades(candleStickData, openTrades, exchange, aTradeAmount, aSymbol);
                await CloseTrades(candleStickData, openTrades, exchange, aSymbol);
            }
        }

        private async Task MakeTrades(List<CandleStickData> someCandleStickData, List<Trade> someOpenTrades, Exchange anExchange, decimal aTradeAmount, string aCoreSymbol) {
            Console.WriteLine($"Looking for trades on the {anExchange.Name} exchange");
            foreach (var candlestickData in someCandleStickData) {
                var openTrade = someOpenTrades.Find(eachOpenTrade => eachOpenTrade.Symbol == candlestickData.Symbol);
                if (openTrade != null) continue;
                var currentPrice = await anExchange.GetSymbolPrice(candlestickData.Symbol);
                if (!CandleStickDataMeetsCriteria(candlestickData, currentPrice)) continue;
                var fromToCurrency = CurrencyUtil.ParseFromToCurrency(aCoreSymbol, candlestickData.Symbol);
                var success = await anExchange.Convert(fromToCurrency.FromCurrency, fromToCurrency.ToCurrency, aTradeAmount, Guid.Empty, true, TEST_MODE, candlestickData.Precision);
                if (!success) continue;
                var trade = Trade.New(candlestickData.Symbol, anExchange.Name, currentPrice, candlestickData.Vwap, currentPrice, 0, Status.OPEN, aCoreSymbol);
                SqlHelper.Insert(trade);
                Console.WriteLine($"Successful trade for {candlestickData.Symbol} with rsi = {candlestickData.Rsi} with average volume of {candlestickData.AverageVolume} with vwap of {candlestickData.Vwap} with price of {currentPrice}");
            }
        }

        private async Task CloseTrades(List<CandleStickData> someCandleStickData, List<Trade> someOpenTrades, Exchange anExchange, string aCoreSymbol) {
            foreach (var trade in someOpenTrades) {
                var associatedCandlestickData = someCandleStickData.Find(eachCandlestickData => eachCandlestickData.Symbol == trade.Symbol);
                if (associatedCandlestickData == null || associatedCandlestickData.CandleSticks.Count == 0) continue;
                var currentCandlestick = associatedCandlestickData.CandleSticks[^1];
                var currentPrice = await anExchange.GetSymbolPrice(trade.Symbol);
                if ((currentCandlestick.Bearish && currentPrice > trade.TakeProfit) || currentPrice<trade.StopLoss) {
                    var fromToCurrency = CurrencyUtil.ParseFromToCurrency(aCoreSymbol, associatedCandlestickData.Symbol);
                    var success = await anExchange.Convert(fromToCurrency.FromCurrency, fromToCurrency.ToCurrency, 0, Guid.Empty, false, TEST_MODE, associatedCandlestickData.Precision);
                    if (!success) continue;
                    trade.Status = Status.COMPLETED;
                    var currentBalance = await anExchange.GetCurrentBalance(aCoreSymbol);
                    trade.Balance = currentBalance;
                    trade.SellPrice = currentPrice;
                    trade.DateClosed = DateTime.Now.ToString();
                    trade.Profit = trade.SellPrice - trade.PurchasePrice;
                    SqlHelper.Update(trade);
                    Console.WriteLine($"After closing {trade.Symbol} at price of {currentPrice} with remaining {aCoreSymbol} balance = {currentBalance}");
                }
            }
        }

        private bool CandleStickDataMeetsCriteria(CandleStickData someCandlestickData, decimal aCurrentPrice) {
            var candlestickLength = someCandlestickData.CandleSticks.Count;
            if (candlestickLength < 5) return false;
            var currentCandleStick = someCandlestickData.CandleSticks[candlestickLength - 1];
            if (aCurrentPrice > someCandlestickData.Vwap) return false;
            var volumeThreshold = someCandlestickData.AverageVolume * 2;
            if(currentCandleStick.Volume < volumeThreshold) return false;
            if (currentCandleStick.Range == 0) return false;
            if (currentCandleStick.Bearish) return false;
            if (!currentCandleStick.Doji && currentCandleStick.OpenClosePercentOfRange <= 80) return false;
            for (var i = candlestickLength - 5; i < candlestickLength - 1; i++) {
                if (!someCandlestickData.CandleSticks[i].Bearish) return false;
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