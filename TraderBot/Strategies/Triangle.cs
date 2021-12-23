using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Trader.Exchanges;
using Trader.Models;
using Trader.Utils;
using Utilities;

namespace Trader.Strategies {
    public class Triangle : Strategy {
        private const decimal THRESHOLD_AMOUNT = (decimal) 1.004;

        public override Task Start(string aSymbol) {
            while (true) {
                Process(aSymbol);
                ThreadingUtil.WaitXSeconds(5);
            }
        }

        private async void Process(string aSymbol) {
            var exchanges = new List<Exchange>();
            await InitializeExchanges(exchanges, aSymbol);
            foreach (var exchange in exchanges) {
                var success = await exchange.CancelOrder("AKITA_USDT", 123);
                //var success = await exchange.Convert("USD", "BTC", 100000, Guid.NewGuid(), true, false, 0);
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
                var step1Amount = sell ? triangularPair.Coin1.Bid : InverseAmount(triangularPair.Coin1.Ask);

                var secondSymbol = triangularPair.Coin1.Name.Replace(aStartingSymbol, "");
                sell = triangularPair.Coin2.Name.StartsWith(secondSymbol);
                var step2Amount = sell ? step1Amount * triangularPair.Coin2.Bid : step1Amount / triangularPair.Coin2.Ask;

                var thirdSymbol = triangularPair.Coin2.Name.Replace(secondSymbol, "");
                sell = triangularPair.Coin3.Name.StartsWith(thirdSymbol);
                var step3Amount = sell ? step2Amount * triangularPair.Coin3.Bid : step2Amount / triangularPair.Coin3.Ask;

                if (step3Amount > highestAmount && step3Amount < 2) {
                    highestAmount = step3Amount;
                    highestTrianglePair = triangularPair;
                }
            }
            Console.WriteLine($"Triangle highest results in {highestAmount} for {highestTrianglePair.Coin1.Name}, {highestTrianglePair.Coin2.Name}, {highestTrianglePair.Coin3.Name}");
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
            var fromToCurrency = CurrencyUtil.ParseFromToCurrency(aSymbol, aTriangularPair.Coin1.Name);
            var buy = fromToCurrency.ToCurrency == aSymbol;
            var success = await anExchange.Convert(fromToCurrency.FromCurrency, fromToCurrency.ToCurrency, 0, Guid.Empty, buy, false, -1);
            if (!success) return;

            var secondSymbol = fromToCurrency.ToCurrency == aSymbol ? fromToCurrency.FromCurrency : fromToCurrency.ToCurrency;
            fromToCurrency = CurrencyUtil.ParseFromToCurrency(secondSymbol, aTriangularPair.Coin2.Name);
            buy = fromToCurrency.ToCurrency == secondSymbol;
            success = await anExchange.Convert(fromToCurrency.FromCurrency, fromToCurrency.ToCurrency, 0, Guid.Empty, buy, false, -1);
            if (!success) return;

            var thirdSymbol = fromToCurrency.ToCurrency == secondSymbol ? fromToCurrency.FromCurrency : fromToCurrency.ToCurrency;
            fromToCurrency = CurrencyUtil.ParseFromToCurrency(thirdSymbol, aTriangularPair.Coin3.Name);
            buy = fromToCurrency.ToCurrency == thirdSymbol;
            success = await anExchange.Convert(fromToCurrency.FromCurrency, fromToCurrency.ToCurrency, 0, Guid.Empty, buy, false, -1);

            var currentBalance = await anExchange.GetCurrentBalance(aSymbol);
            Console.WriteLine($"Balance after triangle is {currentBalance}");
        }

        private async Task InitializeExchanges(List<Exchange> someExchanges, string aSymbol) => someExchanges.Add(Exchanges.Bitmart.AuthenticateNew("ADMIN", aSymbol));
    }
}