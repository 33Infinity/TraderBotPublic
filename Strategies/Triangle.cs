using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Trader.Exchanges;
using Trader.Models;
using Trader.Utils;

namespace Trader.Strategies {
    public class Triangle : Strategy {
        private const decimal THRESHOLD_AMOUNT = (decimal) 1.005;

        public override Task Start(string aSymbol) {
            while (true) {
                Process(aSymbol);
                Thread.Sleep(5000);
            }
        }

        private async void Process(string aSymbol) {
            var exchanges = new List<Exchange>();
            await InitializeExchanges(exchanges, aSymbol);
            foreach (var exchange in exchanges) {
                var triangularPairs = await exchange.GetTriangularPairs();
                var profitableTriangularPair = ProfitableTrianglePair(triangularPairs, aSymbol);
                if (profitableTriangularPair == null) continue;
                Console.WriteLine("Executing Triangle");
                await ExecuteTriangle(profitableTriangularPair, exchange, aSymbol);
            }
        }

        private TriangularPair ProfitableTrianglePair(List<TriangularPair> someTriangularPairs, string aStartingSymbol) {
            var highestTrianglePair = new TriangularPair();
            decimal highestAmount = 0;
            foreach (var triangularPair in someTriangularPairs) {
                var sell = triangularPair.Coin1.Name.StartsWith(aStartingSymbol);
                var step1Amount = sell ? triangularPair.Coin1.Price : InverseAmount(triangularPair.Coin1.Price);

                var secondSymbol = triangularPair.Coin1.Name.Replace(aStartingSymbol, "");
                sell = triangularPair.Coin2.Name.StartsWith(secondSymbol);
                var step2Amount = sell ? step1Amount * triangularPair.Coin2.Price : step1Amount / triangularPair.Coin2.Price;

                var thirdSymbol = triangularPair.Coin2.Name.Replace(secondSymbol, "");
                sell = triangularPair.Coin3.Name.StartsWith(thirdSymbol);
                var step3Amount = sell ? step2Amount * triangularPair.Coin3.Price : step2Amount / triangularPair.Coin3.Price;

                if (step3Amount > highestAmount && step3Amount < 2) {
                    highestAmount = step3Amount;
                    highestTrianglePair = triangularPair;
                }
                Console.WriteLine($"Triangle results in {step3Amount} for {triangularPair.Coin1.Name}, {triangularPair.Coin2.Name}, {triangularPair.Coin3.Name}");
            }
            if (highestAmount >= THRESHOLD_AMOUNT) {
                Console.WriteLine($"$$$$$$$$$$$$$$$$$$$$$$$$$$$$$$$$$ calculated {highestAmount} {highestTrianglePair.Coin1.Name}={highestTrianglePair.Coin1.Price} {highestTrianglePair.Coin2.Name}={highestTrianglePair.Coin2.Price} {highestTrianglePair.Coin3.Name}={highestTrianglePair.Coin3.Price}");
                return highestTrianglePair;
            }
            return null;
        }

        private decimal InverseAmount(decimal anAmountToInvert) {
            if (anAmountToInvert == 0) return 0;
            return 1 / anAmountToInvert;
        }

        private async Task ExecuteTriangle(TriangularPair aTriangularPair, Exchange anExchange, string aSymbol) {
            //var currentBalanceBTC = await anExchange.GetCurrentBalance("BTC");

            var currentBalance = await anExchange.GetCurrentBalance(aSymbol);
            Console.WriteLine($"Current balance of {aSymbol} = {currentBalance}");
            if (currentBalance <= 0) return;
            var fromToCurrency = CurrencyUtil.ParseFromToCurrency(aSymbol, aTriangularPair.Coin1.Name);
            var success = await anExchange.Convert(fromToCurrency.FromCurrency, fromToCurrency.ToCurrency, currentBalance, Guid.Empty, fromToCurrency.ToCurrency == aSymbol, false);
            if (!success) return;

            var secondSymbol = fromToCurrency.ToCurrency == aSymbol ? fromToCurrency.FromCurrency : fromToCurrency.ToCurrency;
            currentBalance = await anExchange.GetCurrentBalance(secondSymbol);
            Console.WriteLine($"Current balance of {secondSymbol} = {currentBalance}");
            if (currentBalance <= 0) return;
            fromToCurrency = CurrencyUtil.ParseFromToCurrency(secondSymbol, aTriangularPair.Coin2.Name);
            success = await anExchange.Convert(fromToCurrency.FromCurrency, fromToCurrency.ToCurrency, currentBalance, Guid.Empty, fromToCurrency.ToCurrency == secondSymbol, false);
            if (!success) return;

            var thirdSymbol = fromToCurrency.ToCurrency == secondSymbol ? fromToCurrency.FromCurrency : fromToCurrency.ToCurrency;
            currentBalance = await anExchange.GetCurrentBalance(thirdSymbol);
            Console.WriteLine($"Current balance of {thirdSymbol} = {currentBalance}");
            if (currentBalance <= 0) return;
            fromToCurrency = CurrencyUtil.ParseFromToCurrency(thirdSymbol, aTriangularPair.Coin3.Name);
            success = await anExchange.Convert(fromToCurrency.FromCurrency, fromToCurrency.ToCurrency, currentBalance, Guid.Empty, fromToCurrency.ToCurrency == thirdSymbol, false);

            currentBalance = await anExchange.GetCurrentBalance(aSymbol);
            Console.WriteLine($"Balance after triangle is {currentBalance}");
        }

        private async Task InitializeExchanges(List<Exchange> someExchanges, string aSymbol) => someExchanges.Add(await Exchanges.Binance.AuthenticateNew(aSymbol));
    }
}