using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using BusinessObjects;
using Trader.Exchanges;
using Trader.Static.Actions;
using Trader.Utils;
using Utilities;

namespace Trader.Strategies {
    public class Bandwagon : Strategy {
        protected override bool TEST_MODE { get; set; } = true;
        protected override double TAKE_PROFIT_PERCENT { get; set; } = 1;
        protected override double STOP_LOSS_PERCENT { get; set; } = .5;
        protected override string GetClassName() => "Bandwagon";
        private const int CANDLESTICK_INTERVAL = Static.CandlestickInterval.ONEMINUTE;
        private const int VOLUME_MULTIPLIER = 10;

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

        protected override bool Buy(CandlestickChartBO aCandlestickChart) {
            if (!aCandlestickChart.ValidChart()) return false;
            var candlestickLength = aCandlestickChart.Candlesticks.Count;
            if (candlestickLength <= 14) return false;
            var currentCandlestick = aCandlestickChart.Candlesticks[^1];
            if (currentCandlestick.Rsi <= 1) return false;
            if (currentCandlestick.Rsi > 30) return false;
            if (currentCandlestick.Volume < aCandlestickChart.AverageVolume * VOLUME_MULTIPLIER) return false;
            var takerBuyBaseAssetVolume = currentCandlestick.TakerBuyBaseAssetVolume;
            var takerSellBaseAssetVolume = currentCandlestick.Volume - takerBuyBaseAssetVolume;
            if (takerBuyBaseAssetVolume < takerSellBaseAssetVolume) return false; 
            return true;
        }

        protected override bool Sell(CandlestickChartBO aCandlestickChart, double aCurrentPrice, TradeBO aTrade) {
            if (aCurrentPrice > aTrade.TakeProfit) return true;
            if (aCurrentPrice < aTrade.StopLoss) return true;
            return false;
        }
        protected override double GetTradeAmount() => (double)50;//await exchange.GetCurrentBalance(aSymbol)/40;
        protected override int GetCandlestickInterval() => CANDLESTICK_INTERVAL;
        protected override async Task InitializeExchanges(List<Exchange> someExchanges, string aUsername, string aSymbol) => someExchanges.Add(await Binance.AuthenticateNew(aUsername, aSymbol));
    }
}
