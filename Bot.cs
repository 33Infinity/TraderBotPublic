using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Threading.Tasks;
using System.Xml.Linq;
using System.Xml.XPath;
using Binance.Net;
using Binance.Net.Enums;
using Binance.Net.Objects;
using Binance.Net.Objects.Spot.MarketStream;
using CryptoExchange.Net.Authentication;
using CryptoExchange.Net.Logging;
using Microsoft.Extensions.Logging;
using Trader.Exchanges;
using Trader.Strategies;
using Trader.Utils;

namespace Trader {
    public class Bot {
        private static void Main(string[] args) {
            SubscribeToSpotUserStream();
            Console.ReadLine();
            //ProcessTriangleStrategy();
            //while (!Console.KeyAvailable)
            //    Environment.Exit(0);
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

        private static async Task SubscribeToSpotUserStream()
        {
            //var socketClient = new BinanceSocketClient();
            // Subscribe to a user stream
            var restClient = new BinanceClient();
            //var listenKeyResult = await restClient.Spot.UserStream.StartUserStreamAsync();
            var test = await restClient.Spot.Market.GetTickersAsync();
            var blah = test;
        }


    }
}