using System;
using System.Collections.Generic;
using Trader.Exchanges;
using Trader.Strategies;

namespace Trader {
    public class Bot {
        private static void Main(string[] args) {
            ProcessTriangleStrategy();
            while (!Console.KeyAvailable)
                Environment.Exit(0);
        }

        private static void ProcessArbitrageStrategy(){}

        private static void ProcessAverageStrategy() {
            var averageParticipatingExchanges = new List<Exchange> {Bitmart.AuthenticateNew()};
            var averageStrategy = Average.New(averageParticipatingExchanges);
            averageStrategy.Start(true);
        }

        private static void ProcessTriangleStrategy() {
            var triangleStrategy = new Triangle();
            triangleStrategy.Start(false);
        }
    }
}