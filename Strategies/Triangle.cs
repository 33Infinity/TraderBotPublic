using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Trader.Exchanges;
using Trader.Models;
using Trader.Static;

namespace Trader.Strategies {
    public class Triangle : Strategy {
        private const decimal THRESHOLD_AMOUNT = (decimal) 1.009;

        public override Task Start(bool isPaper) {
            while (true) {
                Process();
                Thread.Sleep(5000);
            }
        }

        private void Process() {
            var exchanges = new List<Exchange>();
            InitializeExchanges(exchanges);
            var triangularPairs = new List<TriangularPair>();
            InitializeTriangularPairs(triangularPairs, exchanges);
            foreach (var exchange in exchanges) {
                var coins = new List<Coin>();
                PopulateCoins(coins, new List<Exchange> {exchange});
                var profitableTriangularPair = ProfitableTrianglePair(triangularPairs, coins);
                if (profitableTriangularPair == null) continue;
                ExecuteTriangle(profitableTriangularPair, exchange, coins);
            }
        }

        private TriangularPair ProfitableTrianglePair(List<TriangularPair> someTriangularPairs, List<Coin> someCoins) {
            foreach (var triangularPair in someTriangularPairs) {
                var coin1 = someCoins.Find(eachCoin => eachCoin.Name == triangularPair.Coin1);
                var coin2 = someCoins.Find(eachCoin => eachCoin.Name == triangularPair.Coin2);
                var coin3 = someCoins.Find(eachCoin => eachCoin.Name == triangularPair.Coin3);
                if (coin1 == null || coin2 == null || coin3 == null) continue;
                //var step1Amount = InverseAmount(coin1.Ask);
                //var step2Amount = step1Amount * coin2.Bid;
                //var step3Amount = step2Amount * coin3.Bid;
                var step1Amount = InverseAmount(coin1.Price);
                var step2Amount = step1Amount * coin2.Price;
                var step3Amount = step2Amount * coin3.Price;
                Console.WriteLine($"Triangle results in {step3Amount} for {coin1.Name}, {coin2.Name}, {coin3.Name}");
                if (step3Amount >= THRESHOLD_AMOUNT) {
                    Console.WriteLine($"$$$$$$$$$$$$$$$$$$$$$$$$$$$$$$$$$ {step3Amount} for {coin1.Name}, {coin2.Name}, {coin3.Name}");
                    return triangularPair;
                }
            }
            return null;
        }

        private decimal InverseAmount(decimal anAmountToInvert) {
            if (anAmountToInvert == 0) return 0;
            return 1 / anAmountToInvert;
        }

        private async Task ExecuteTriangle(TriangularPair aTriangularPair, Exchange anExchange, List<Coin> someCoins) {
            var coin1 = someCoins.Find(eachCoin => eachCoin.Name == aTriangularPair.Coin1);
            var coin2 = someCoins.Find(eachCoin => eachCoin.Name == aTriangularPair.Coin2);
            var coin3 = someCoins.Find(eachCoin => eachCoin.Name == aTriangularPair.Coin3);
            if (coin1 == null || coin2 == null || coin3 == null) return;
            var currentBalance = await anExchange.GetCurrentBalance(aTriangularPair.Coin1.Split('_')[1]);
            await anExchange.Convert(aTriangularPair.Coin1.Split('_')[0], aTriangularPair.Coin1.Split('_')[1], currentBalance, new Guid(), true);
            currentBalance = await anExchange.GetCurrentBalance(aTriangularPair.Coin2.Split('_')[0]);
            await anExchange.Convert(aTriangularPair.Coin2.Split('_')[0], aTriangularPair.Coin2.Split('_')[1], currentBalance, new Guid(), false);
            currentBalance = await anExchange.GetCurrentBalance(aTriangularPair.Coin3.Split('_')[0]);
            var converted = await anExchange.Convert(aTriangularPair.Coin3.Split('_')[0], aTriangularPair.Coin3.Split('_')[1], currentBalance, new Guid(), false);
        }

        private void InitializeExchanges(List<Exchange> someExchanges) => someExchanges.Add(Bitmart.AuthenticateNew());

        private void InitializeTriangularPairs(List<TriangularPair> someTriangularPairs, List<Exchange> someExchanges) {
            someTriangularPairs.AddRange(someExchanges.Select(anExchange => TriangularPair.New(anExchange.CurrencyPairs[CurrencyPairKeys.LTC_BTC],
                anExchange.CurrencyPairs[CurrencyPairKeys.LTC_ETH],
                anExchange.CurrencyPairs[CurrencyPairKeys.ETH_BTC])));
            //someTriangularPairs.AddRange(someExchanges.Select(anExchange => TriangularPair.New(anExchange.CurrencyPairs[CurrencyPairKeys.XLM_BTC],
            //    anExchange.CurrencyPairs[CurrencyPairKeys.XLM_ETH],
            //    anExchange.CurrencyPairs[CurrencyPairKeys.ETH_BTC])));
        }

        private class TriangularPair {
            public string Coin1 { get; }
            public string Coin2 { get; }
            public string Coin3 { get; }

            private TriangularPair(string aCoin1, string aCoin2, string aCoin3) {
                Coin1 = aCoin1;
                Coin2 = aCoin2;
                Coin3 = aCoin3;
            }

            public static TriangularPair New(string aCoin1, string aCoin2, string aCoin3) => new TriangularPair(aCoin1, aCoin2, aCoin3);
        }
    }
}