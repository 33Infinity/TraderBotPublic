using System;
using System.Collections.Generic;
using Trader.Exchanges;
using Trader.Strategies; //***REMOVED***

namespace Trader {
    public class Bot {
        private static void Main(string[] args) {
            //Console.ReadLine();
            ProcessTriangleStrategy("BTC");
            while (!Console.KeyAvailable)
                Environment.Exit(0);
        }

        private static void ProcessArbitrageStrategy() { }

        private static void ProcessAverageStrategy() {
            var averageParticipatingExchanges = new List<Exchange> {Bitmart.AuthenticateNew()};
            var averageStrategy = Average.New(averageParticipatingExchanges);
            averageStrategy.Start("");
        }

        private static void ProcessTriangleStrategy(string aSymbol) {
            var triangleStrategy = new Triangle();
            triangleStrategy.Start(aSymbol);
        }
    }
}