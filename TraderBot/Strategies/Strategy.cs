using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BusinessObjects;
using Trader.Exchanges;
using Trader.Models;
using Trader.Static.Actions;
using Trader.Storage;
using Utilities;
using Action = Trader.Models.Action;

namespace Trader.Strategies {
    public abstract class Strategy {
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
        protected virtual async Task MakeTrades(List<CandlestickChartBO> someCandleStickCharts, List<TradeBO> someOpenTrades, Exchange anExchange, decimal aTradeAmount, string aCoreSymbol) { }
        protected virtual async Task CloseTrades(List<CandlestickChartBO> someCandleStickCharts, List<TradeBO> someOpenTrades, Exchange anExchange, string aCoreSymbol) { }
        protected double GetTradingFee(double aTradeAmount) => aTradeAmount * .001 * 2;
    }
}