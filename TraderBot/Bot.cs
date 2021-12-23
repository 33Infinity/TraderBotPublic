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
            //TODO: Get following from db
            ProcessBottomReversalStrategy("USD");
     
            while (!Console.KeyAvailable)
                Environment.Exit(0);
        }

        //private static void ProcessArbitrageStrategy() { }

        //private static async void ProcessAverageStrategy() {
        //    var averageParticipatingExchanges = new List<Exchange> { Exchanges.Bitmart.AuthenticateNew(ADMINUSERNAME) };
        //    var averageStrategy = Average.New(averageParticipatingExchanges);
        //    await averageStrategy.Start("");
        //}

        //private static async void ProcessTriangleStrategy(string aSymbol) {
        //    var triangleStrategy = new Triangle();
        //    await triangleStrategy.Start(aSymbol);
        //}

        private static async void ProcessBottomReversalStrategy(string aSymbol) {
            var bottomReversalStrategy = new BottomReversal();
            await bottomReversalStrategy.Start(ADMINUSERNAME, aSymbol);
        }
    }
}