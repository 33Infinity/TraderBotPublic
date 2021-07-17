using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Trader.Exchanges;
using Trader.Models;
using Trader.Static;

namespace Trader.Strategies {
    public class Triangle : Strategy {
        private const decimal THRESHOLD_AMOUNT = (decimal) 1.005;

        public override void Start(bool isPaper) {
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
                ExecuteTriangle(profitableTriangularPair, exchange);
            }
        }

        private TriangularPair ProfitableTrianglePair(List<TriangularPair> someTriangularPairs, List<Coin> someCoins) {
            foreach (var triangularPair in someTriangularPairs) {
                var coin1 = someCoins.Find(eachCoin => eachCoin.Name == triangularPair.Coin1);
                var coin2 = someCoins.Find(eachCoin => eachCoin.Name == triangularPair.Coin2);
                var coin3 = someCoins.Find(eachCoin => eachCoin.Name == triangularPair.Coin3);
                if (coin1 == null || coin2 == null || coin3 == null) continue;
                var element1 = InverseAmount(coin1.Bid);
                var element2 = InverseAmount(coin2.Ask);
                var element3 = coin3.Bid;
                var result = element1 / element2 * element3;
                Console.WriteLine($"Triangle results in {result} for {coin1.Name}, {coin2.Name}, {coin3.Name}");
                if (result >= THRESHOLD_AMOUNT) return triangularPair;
            }
            return null;
        }

        private decimal InverseAmount(decimal anAmountToInvert) {
            if (anAmountToInvert == 0) return 0;
            return 1 / anAmountToInvert;
        }

        private void ExecuteTriangle(TriangularPair aTriangularPair, Exchange anExchange) { }

        private void InitializeExchanges(List<Exchange> someExchanges) => someExchanges.Add(Bitmart.AuthenticateNew());

        private void InitializeTriangularPairs(List<TriangularPair> someTriangularPairs, List<Exchange> someExchanges) {
            someTriangularPairs.AddRange(someExchanges.Select(anExchange => TriangularPair.New(anExchange.CurrencyPairs[CurrencyPairKeys.LTC_BTC],
                anExchange.CurrencyPairs[CurrencyPairKeys.LTC_ETH],
                anExchange.CurrencyPairs[CurrencyPairKeys.ETH_BTC])));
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