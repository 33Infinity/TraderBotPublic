using System.Collections.Generic;
using System.Threading.Tasks;
using Trader.Exchanges;
using Trader.Models;
using Trader.Utils;

namespace Trader.Strategies {
    public class BottomReversal : Strategy {
        public override Task Start(string aSymbol) {
            while (true) {
                Process(aSymbol);
                ThreadingUtil.WaitXSeconds(30);
            }
        }

        private async void Process(string aSymbol) {
            var exchanges = new List<Exchange>();
            await InitializeExchanges(exchanges, aSymbol);
            foreach (var exchange in exchanges) {
                var candleStickData = exchange.GetCandleStickData(aSymbol);

            }
        }

        private bool CandleStickDataMeetsCriteria(CandleStickData someCandlestickData) {
            if (someCandlestickData.CandleSticks.Count <= 5) return false;
            //Some logic for last candlestick
            for (var i = someCandlestickData.CandleSticks.Count - 5; i < someCandlestickData.CandleSticks.Count-1; i++) {
                if (!BearishCandle(someCandlestickData.CandleSticks[i])) return false;
            }
            return true;
        }

        private bool BearishCandle(CandleStick aCandleStick) => aCandleStick.Close < aCandleStick.Open;

        private async Task InitializeExchanges(List<Exchange> someExchanges, string aSymbol) => someExchanges.Add(await Binance.AuthenticateNew(aSymbol));
    }
}