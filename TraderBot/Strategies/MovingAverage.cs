using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Trader.Exchanges;
using Trader.Static.Actions;
using Trader.Utils;
using Utilities;
using BusinessObjects;
using BusinessObjects.Models;

namespace Trader.Strategies {
    public class MovingAverage : Strategy {
        protected override bool TEST_MODE { get; set; } = true;
        protected override double TAKE_PROFIT_PERCENT { get; set; } = 1;
        protected override double STOP_LOSS_PERCENT { get; set; } = .5;
        private const string MOVING_AVERAGE_TYPE = MovingAverageType.EXPONENTIAL;
        private const int CANDLESTICK_INTERVAL = Static.CandlestickInterval.ONEMINUTE;
        protected override string GetClassName() => "Moving Average";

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

        protected override bool Buy(CandlestickChartBO aCandlestickChart) {
            if (!aCandlestickChart.ValidChart()) return false;
            var candlestickLength = aCandlestickChart.Candlesticks.Count;
            if (candlestickLength <= 14) return false;
            var currentCandlestick = aCandlestickChart.Candlesticks[^1];
            var previousCandlestick = aCandlestickChart.Candlesticks[^2];
            if (currentCandlestick.Volume == 0) return false;
            return MeetsMovingAverageCriteria(currentCandlestick, previousCandlestick);
        }

        protected override bool Sell(CandlestickChartBO aCandlestickChart, double aCurrentPrice, TradeBO aTrade) {
            if (aCurrentPrice > aTrade.TakeProfit) return true;
            if (aCurrentPrice < aTrade.StopLoss) return true;
            var currentCandlestick = aCandlestickChart.Candlesticks[^1];
            var previousCandlestick = aCandlestickChart.Candlesticks[^2];
            if (currentCandlestick.MovingAverageByPeriodAndType(7, MOVING_AVERAGE_TYPE).Value < currentCandlestick.MovingAverageByPeriodAndType(21, MOVING_AVERAGE_TYPE).Value && 
                currentCandlestick.MovingAverageByPeriodAndType(7, MOVING_AVERAGE_TYPE).Value < currentCandlestick.MovingAverageByPeriodAndType(77, MOVING_AVERAGE_TYPE).Value) return true;
            return false;
        }

        private bool MeetsMovingAverageCriteria(CandlestickBO aCurrentCandlestick, CandlestickBO aPreviousCandlestick) {
            if (aCurrentCandlestick.MovingAverageByPeriodAndType(7, MOVING_AVERAGE_TYPE).Value <= aCurrentCandlestick.MovingAverageByPeriodAndType(21, MOVING_AVERAGE_TYPE).Value) return false;
            if (aCurrentCandlestick.MovingAverageByPeriodAndType(7, MOVING_AVERAGE_TYPE).Value <= aCurrentCandlestick.MovingAverageByPeriodAndType(77, MOVING_AVERAGE_TYPE).Value) return false;
            if (aCurrentCandlestick.MovingAverageByPeriodAndType(7, MOVING_AVERAGE_TYPE).Value <= aCurrentCandlestick.MovingAverageByPeriodAndType(230, MOVING_AVERAGE_TYPE).Value) return false;
            if (aCurrentCandlestick.MovingAverageByPeriodAndType(21, MOVING_AVERAGE_TYPE).Value <= aCurrentCandlestick.MovingAverageByPeriodAndType(77, MOVING_AVERAGE_TYPE).Value) return false;
            if (aCurrentCandlestick.MovingAverageByPeriodAndType(77, MOVING_AVERAGE_TYPE).Value <= aCurrentCandlestick.MovingAverageByPeriodAndType(230, MOVING_AVERAGE_TYPE).Value) return false;
            if (aCurrentCandlestick.MovingAverageByPeriodAndType(7, MOVING_AVERAGE_TYPE).Value <= aPreviousCandlestick.MovingAverageByPeriodAndType(7, MOVING_AVERAGE_TYPE).Value) return false;
            if (aCurrentCandlestick.MovingAverageByPeriodAndType(21, MOVING_AVERAGE_TYPE).Value <= aPreviousCandlestick.MovingAverageByPeriodAndType(21, MOVING_AVERAGE_TYPE).Value) return false;
            if (aCurrentCandlestick.MovingAverageByPeriodAndType(77, MOVING_AVERAGE_TYPE).Value <= aPreviousCandlestick.MovingAverageByPeriodAndType(77, MOVING_AVERAGE_TYPE).Value) return false;
            if (aCurrentCandlestick.MovingAverageByPeriodAndType(230, MOVING_AVERAGE_TYPE).Value <= aPreviousCandlestick.MovingAverageByPeriodAndType(230, MOVING_AVERAGE_TYPE).Value) return false;
            return true;
        }

        protected override async Task InitializeExchanges(List<Exchange> someExchanges, string aUsername, string aSymbol) => someExchanges.Add(await Binance.AuthenticateNew(aUsername, aSymbol));
    }
}
