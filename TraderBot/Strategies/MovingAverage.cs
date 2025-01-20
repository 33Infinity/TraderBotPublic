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
        private const string MOVING_AVERAGE_TYPE = MovingAverageType.SIMPLE;
        private const int CANDLESTICK_INTERVAL = Static.CandlestickInterval.FIVEMINUTE;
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

        protected override double GetTradeAmount() => (double)100;//await exchange.GetCurrentBalance(aSymbol)/40;
        protected override int GetCandlestickInterval() => CANDLESTICK_INTERVAL;

        protected override bool Buy(CandlestickChartBO aCandlestickChart) {
            if (!aCandlestickChart.ValidChart()) return false;
            var candlestickLength = aCandlestickChart.Candlesticks.Count;
            if (candlestickLength <= 14) return false;
            var currentCandlestick = aCandlestickChart.Candlesticks[^1];
            var previousCandlestick = aCandlestickChart.Candlesticks[^2];
            if (currentCandlestick.Volume == 0) return false;
            return MeetsMovingAverageCriteria(currentCandlestick, previousCandlestick, aCandlestickChart.Candlesticks);
        }

        protected override bool Sell(CandlestickChartBO aCandlestickChart, double aCurrentPrice, TradeBO aTrade) {
            if (aCurrentPrice > aTrade.TakeProfit) return true;
            if (aCurrentPrice < aTrade.StopLoss) return true;
            return false;
        }

        private bool MeetsMovingAverageCriteria(CandlestickBO aCurrentCandlestick, CandlestickBO aPreviousCandlestick, List<CandlestickBO> someCandlesticks) {
            //if(aCurrentCandlestick.Volume < 10000 && aCurrentCandlestick.Close <= 10) return false;
            //if (aCurrentCandlestick.Volume < 5000 && aCurrentCandlestick.Close <= 50) return false;
            if (aCurrentCandlestick.MovingAverageByPeriodAndType(5, MOVING_AVERAGE_TYPE).Value <= aCurrentCandlestick.MovingAverageByPeriodAndType(8, MOVING_AVERAGE_TYPE).Value) return false;
            if (aCurrentCandlestick.MovingAverageByPeriodAndType(5, MOVING_AVERAGE_TYPE).Value <= aCurrentCandlestick.MovingAverageByPeriodAndType(13, MOVING_AVERAGE_TYPE).Value) return false;
            if (aCurrentCandlestick.MovingAverageByPeriodAndType(8, MOVING_AVERAGE_TYPE).Value <= aCurrentCandlestick.MovingAverageByPeriodAndType(13, MOVING_AVERAGE_TYPE).Value) return false;
            
            if (aCurrentCandlestick.MovingAverageByPeriodAndType(5, MOVING_AVERAGE_TYPE).Value <= aPreviousCandlestick.MovingAverageByPeriodAndType(5, MOVING_AVERAGE_TYPE).Value) return false;
            if (aCurrentCandlestick.MovingAverageByPeriodAndType(8, MOVING_AVERAGE_TYPE).Value <= aPreviousCandlestick.MovingAverageByPeriodAndType(8, MOVING_AVERAGE_TYPE).Value) return false;
            if (aCurrentCandlestick.MovingAverageByPeriodAndType(13, MOVING_AVERAGE_TYPE).Value <= aPreviousCandlestick.MovingAverageByPeriodAndType(13, MOVING_AVERAGE_TYPE).Value) return false;

            if (aCurrentCandlestick.MovingAverageByPeriodAndType(5, MOVING_AVERAGE_TYPE).Value > aCurrentCandlestick.MovingAverageByPeriodAndType(8, MOVING_AVERAGE_TYPE).Value &&
                    aCurrentCandlestick.MovingAverageByPeriodAndType(5, MOVING_AVERAGE_TYPE).Value > aCurrentCandlestick.MovingAverageByPeriodAndType(13, MOVING_AVERAGE_TYPE).Value) return true;

            return false;
            //if (aCurrentCandlestick.Close < aCurrentCandlestick.MovingAverageByPeriodAndType(5, MOVING_AVERAGE_TYPE).Value) return false;
            //if (aCurrentCandlestick.Close < aCurrentCandlestick.MovingAverageByPeriodAndType(200, MOVING_AVERAGE_TYPE).Value) return false;

                //return CurrentFMALessThanAllSMA(someCandlesticks);
        }

        private bool CurrentFMALessThanAllSMA(List<CandlestickBO> someCandlesticks) {
            var currentCandlestick = someCandlesticks[^1];
            for (int i = 2; i <=4; i++) {
                var candlestick = someCandlesticks[^i];
                if (candlestick.MovingAverageByPeriodAndType(5, MOVING_AVERAGE_TYPE).Value < candlestick.MovingAverageByPeriodAndType(8, MOVING_AVERAGE_TYPE).Value &&
                    candlestick.MovingAverageByPeriodAndType(5, MOVING_AVERAGE_TYPE).Value < candlestick.MovingAverageByPeriodAndType(13, MOVING_AVERAGE_TYPE).Value) {
                    return true;
                }
            }
            return false;
        }

        protected override async Task InitializeExchanges(List<Exchange> someExchanges, string aUsername, string aSymbol) => someExchanges.Add(await Exchanges.CharlesSchwab.AuthenticateNew(aUsername));
    }
}
