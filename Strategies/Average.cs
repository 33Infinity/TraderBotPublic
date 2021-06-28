using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading;
using Trader.Exchanges;
using Trader.Models;
using Trader.Static.Actions;
using Trader.Storage;
using Type = Trader.Static.Actions.Type;

namespace Trader.Strategies {
    public class Average : Strategy {
        private static decimal Threshold = 20;
        private List<Exchange> ParticipatingExchanges { get; }

        private Average(List<Exchange> someExchanges) => ParticipatingExchanges = someExchanges;

        public static Average New(List<Exchange> someExchanges) {
            Console.WriteLine($"Current threshold is {Threshold}");
            return new Average(someExchanges);
        }

        public override void Start(bool isPaper) {
            while (true) {
                Process();
                Thread.Sleep(5000);
            }
        }

        private void Process() {
            var exchanges = new List<Exchange>();
            InitializeExchanges(exchanges);
            var coins = new List<Coin>();
            PopulateCoins(coins, exchanges);
            PrintPrices(coins);
            var average = CalculateAverage(coins, Globals.BITCOIN_CURRENCY);
            var exchangeThatMeetsThreshold = ExchangeMeetingThreshold(average, coins);
            if (exchangeThatMeetsThreshold == null) return;
            var workflowId = new Guid();
            var action = StoreAction(workflowId, Type.CONVERSION, Status.PENDING, Strategey.AVERAGE);
            var successfulBuy = Buy(exchangeThatMeetsThreshold, workflowId);
            if (!successfulBuy) {
                action.Status = Status.FAILED;
                SqlHelper.Update(action);
                return;
            }
            WaitTillReadyToSell(average, exchangeThatMeetsThreshold);
            var successfulSell = Sell(exchangeThatMeetsThreshold, workflowId);
            action.Status = successfulSell ? Status.COMPLETED : Status.FAILED;
            SqlHelper.Update(action);
        }

        private void InitializeExchanges(List<Exchange> someExchanges) {
            someExchanges.Add(CoinbasePro.AuthenticateNew());
            someExchanges.Add(Bitmart.AuthenticateNew());
            someExchanges.Add(Bitso.AuthenticateNew());
            someExchanges.Add(BTCAlpha.AuthenticateNew());
            someExchanges.Add(CEXIO.AuthenticateNew());
            someExchanges.Add(CoinbasePro.AuthenticateNew());
            someExchanges.Add(Coinbase.AuthenticateNew());
            someExchanges.Add(CryptoDotCom.AuthenticateNew());
            someExchanges.Add(CurrencyDotCom.AuthenticateNew());
            someExchanges.Add(EXMO.AuthenticateNew());
            someExchanges.Add(Exrates.AuthenticateNew());
            someExchanges.Add(Liquid.AuthenticateNew());
        }

        private decimal CalculateAverage(List<Coin> someCoins, string aCurrencyType) {
            var average = someCoins.Average(eachCoin => eachCoin.Price);
            Console.WriteLine($"Current average price of {aCurrencyType} is {average}");
            Console.WriteLine(Environment.NewLine);
            return average;
        }

        private Exchange ExchangeMeetingThreshold(decimal anAverage, List<Coin> someCoins ) {
            foreach (var coin in someCoins) {
                if (coin.Price >= anAverage || anAverage - coin.Price <= Threshold) continue;
                var exchange = ParticipatingExchanges.Find(eachExchange => eachExchange.Name == coin.Exchange);
                if (exchange != null) return exchange;
            }
            return null;
        }

        private bool Buy(Exchange anExchange, Guid anActionId) {
            var buyAmount = anExchange.GetCurrentBalance(Globals.STATIC_CURRENCY);
            var successfulConversion =  anExchange.Convert(Globals.STATIC_CURRENCY, Globals.BITCOIN_CURRENCY, buyAmount, anActionId);
            Console.WriteLine($"Buying BTC at {buyAmount}");
            return successfulConversion;
        }

        private bool Sell(Exchange anExchange, Guid anActionId) {
            var sellAmount = anExchange.GetCurrentBalance(Globals.BITCOIN_CURRENCY);
            var successfulConversion = anExchange.Convert(Globals.BITCOIN_CURRENCY, Globals.STATIC_CURRENCY, sellAmount, anActionId);
            Console.WriteLine($"Selling BTC at {sellAmount}");
            return successfulConversion;
        }

        private void WaitTillReadyToSell(decimal anAverage, Exchange anExchange) {
            var counter = 0;
            while (counter < 30) {
                var coins = anExchange.GetCoins();
                var currentPrice = coins.Find(eachCoin => eachCoin.Exchange == anExchange.Name)?.Price;
                if (currentPrice != null && currentPrice >= anAverage) return;
                Thread.Sleep(2000);
                counter++;
            }
        }

        private void PrintPrices(List<Coin> someCoins) {
            foreach (var coin in someCoins) {
                Console.WriteLine($"The price of {coin.Name} for exchange {coin.Exchange} is {coin.Price}");
            }
            Console.WriteLine(Environment.NewLine);
        }
    }
}