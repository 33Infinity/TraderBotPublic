using System;
using System.Collections.Generic;
using Trader.Exchanges;
using Trader.Strategies; //***REMOVED***

namespace Trader {
    public class Bot {
        private const string ADMINUSERNAME = "ADMIN";
        private static void Main(string[] args) {
            //Console.ReadLine();
            //ProcessTriangleStrategy("BTC");
            //ProcessBottomReversalStrategy("USD");
            Test();
     
            while (!Console.KeyAvailable)
                Environment.Exit(0);
        }

        private static async void Test() {
            //var bitmart = Exchanges.Bitmart.AuthenticateNew(ADMINUSERNAME);
            //var balance = await bitmart.GetCurrentBalance("USD");
            //var success = await bitmart.Convert("AKITA_USDT", "BTC_USD", 12, Guid.NewGuid(), true, false, 0);
            //var success = await bitmart.CancelOrder("AKITA_USDT", 123);
            //var blah = await bitmart.GetTime();
            //Console.ReadLine();
            var bitmartExample = new Bitmart.BitmartExample();
            await bitmartExample.Process();
        }

        private static void ProcessArbitrageStrategy() { }

        private static async void ProcessAverageStrategy() {
            var averageParticipatingExchanges = new List<Exchange> { Exchanges.Bitmart.AuthenticateNew(ADMINUSERNAME) };
            var averageStrategy = Average.New(averageParticipatingExchanges);
            await averageStrategy.Start("");
        }

        private static async void ProcessTriangleStrategy(string aSymbol) {
            var triangleStrategy = new Triangle();
            await triangleStrategy.Start(aSymbol);
        }

        private static async void ProcessBottomReversalStrategy(string aSymbol) {
            var bottomReversalStrategy = new BottomReversal();
            await bottomReversalStrategy.Start(aSymbol, 40);
        }
    }
}