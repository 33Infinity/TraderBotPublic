using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Trader.Exchanges;
using Trader.Static.Actions;
using Trader.Utils;
using Utilities;
using BusinessObjects;

namespace Trader.Strategies {
    public class BottomReversal : Strategy {
        private const bool TEST_MODE = false;
        private const int CANDLESTICK_INTERVAL = Static.CandlestickInterval.FIVEMINUTE;
        public override Task Start(string aUsername, string aSymbol) {
            while (true) {
                try {
                    Process(aUsername, aSymbol);
                    ThreadingUtil.WaitXSeconds(30);
                } catch(Exception ex) {
                    Console.WriteLine(ex.Message);
                    ThreadingUtil.WaitXSeconds(5);
                    Start(aUsername, aSymbol);
                    //dont give a fuck keep pushing
                }
            }
        }

        private async void Process(string aUsername, string aSymbol) {
            var exchanges = new List<Exchange>();
            await InitializeExchanges(exchanges, aUsername, aSymbol);
            foreach (var exchange in exchanges) {
                var tradeAmount = (double)50;//await exchange.GetCurrentBalance(aSymbol)/40;
                var tradingPairBOs = TradingPairBO.GetByExchange(exchange.Name);
                var candlestickCharts = new List<CandlestickChartBO>();

                foreach(var tradingPairBO in tradingPairBOs) {
                    var candleStickChart = CandlestickChartBO.GetByExchangeSymbol(exchange.Name, tradingPairBO.Symbol, tradingPairBO.Precision, CANDLESTICK_INTERVAL, Trader.Static.CandlestickDuration.DAY);
                    candlestickCharts.Add(candleStickChart);
                }
                var openTrades = TradeBO.GetByExchangeStatus(exchange.Name, Status.OPEN);
                await MakeTrades(candlestickCharts, openTrades, exchange, tradeAmount.ToInteger(), aSymbol);
                await CloseTrades(candlestickCharts, openTrades, exchange, aSymbol);
            }
        }

        private async Task MakeTrades(List<CandlestickChartBO> someCandleStickCharts, List<TradeBO> someOpenTrades, Exchange anExchange, decimal aTradeAmount, string aCoreSymbol) {
            Console.WriteLine($"Looking for trades on the {anExchange.Name} exchange");
            foreach (var candlestickChart in someCandleStickCharts) {
                var openTrade = someOpenTrades.Find(eachOpenTrade => eachOpenTrade.Symbol == candlestickChart.Symbol);
                if (openTrade != null) continue;
                var currentPrice = await anExchange.GetSymbolPrice(candlestickChart.Symbol);
                if (currentPrice > aTradeAmount || currentPrice == 0) continue;
                if (!CandleStickDataMeetsCriteria(candlestickChart, currentPrice.ToDouble())) continue;
                var fromToCurrency = CurrencyUtil.ParseFromToCurrency(aCoreSymbol, candlestickChart.Symbol);
                var success = await anExchange.Convert(fromToCurrency.FromCurrency, fromToCurrency.ToCurrency, aTradeAmount, Guid.Empty, true, TEST_MODE, candlestickChart.Precision);
                if (!success) continue;
                var trade = TradeBO.New(anExchange.Name, candlestickChart.Symbol, currentPrice.ToDouble(), candlestickChart.Vwap, currentPrice.ToDouble(), 0, Status.OPEN, aCoreSymbol);
                trade.Save();
                Console.WriteLine($"Successful trade for {candlestickChart.Symbol} with rsi = {candlestickChart.Rsi} with average volume of {candlestickChart.AverageVolume} with vwap of {candlestickChart.Vwap} with support line of {candlestickChart.SupportLine} with price of {currentPrice}");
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
            if (!aCandlestickChart.ValidChart()) return false;
            //Console.WriteLine($"Current symbol = {aCandlestickChart.Symbol} rsi = {aCandlestickChart.Rsi}");
            var candlestickLength = aCandlestickChart.Candlesticks.Count;
            if (candlestickLength < 5) return false;
            var currentCandleStick = aCandlestickChart.Candlesticks[candlestickLength - 1];
            if (aCurrentPrice > aCandlestickChart.Vwap) return false;
            var volumeThreshold = aCandlestickChart.AverageVolume;
            if(currentCandleStick.Volume < volumeThreshold) return false;
            if (currentCandleStick.Range == 0) return false;
            if (currentCandleStick.Bearish) return false;
            if (!currentCandleStick.Doji && currentCandleStick.OpenClosePercentOfRange <= 80) return false;
            //Console.WriteLine($"Checking for 4 bearish in  a row. Symbol = {aCandlestickChart.Symbol} Current price = {aCurrentPrice} volume = {currentCandleStick.Volume} average volume = {aCandlestickChart.AverageVolume} vwap = {aCandlestickChart.Vwap} rsi = {aCandlestickChart.Rsi}");
            for (var i = candlestickLength - 5; i < candlestickLength - 1; i++) {
                if (!aCandlestickChart.Candlesticks[i].Bearish) return false;
            }
            Console.WriteLine($"Checking rsi. Symbol = {aCandlestickChart.Symbol} Current price = {aCurrentPrice} volume = {currentCandleStick.Volume} average volume = {aCandlestickChart.AverageVolume} vwap = {aCandlestickChart.Vwap} rsi = {aCandlestickChart.Rsi}");
            if (aCandlestickChart.Rsi > 10 || aCandlestickChart.Rsi == 0) return false;
            if (currentCandleStick.Doji) {
                var relativeOpen = currentCandleStick.High - currentCandleStick.Open;
                if (relativeOpen / currentCandleStick.Range * 100 > 20) return false;
            }
            return true;
        }

        private async Task InitializeExchanges(List<Exchange> someExchanges, string aUsername, string aSymbol) => someExchanges.Add(await Binance.AuthenticateNew(aUsername, aSymbol));
    }
}