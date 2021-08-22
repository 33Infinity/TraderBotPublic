using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.IO;
using System.Xml.Linq;
using System.Xml.XPath;
using Trader.Exchanges;
using Trader.Strategies;
using Trader.Utils;

namespace Trader {
    public class Bot {
        private static void Main(string[] args) {
            //string result = "";
            //var content = File.ReadAllText("C:\\Users\\33Inf\\OneDrive\\Desktop\\crypto.txt");
            //var lines = content.Split("\r\n");
            //foreach (var line in lines) {
            //    if (line == "") break;
            //    var arr = line.Split('\t');
            //    var currency = arr[6].Split(' ')[1];
            //    var amount = arr[6].Split(' ')[0].ToDecimal();
            //    var fee = currency == "BTC" ? amount * 49000 : amount * (decimal)3262.26;
            //    result += fee + System.Environment.NewLine;
            //}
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