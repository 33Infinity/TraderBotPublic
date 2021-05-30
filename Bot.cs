using System;
using System.Collections.Generic;
using Trader.Exchanges;
using Trader.Models;

namespace Trader
{
    public class Bot
    {
        static void Main(string[] args) {
            while (!Console.KeyAvailable) {
                Process();
                System.Threading.Thread.Sleep(10000);
            }
        }

        private static void Process() {
            List<Coin> coins = new List<Coin>();
            Process(coins, CoinbasePro.AuthenticateNew());
            Process(coins, Coinbase.AuthenticateNew());
            Process(coins, CryptoDotCom.AuthenticateNew());
            Process(coins, BTCAlpha.AuthenticateNew());
            Process(coins, CurrencyDotCom.AuthenticateNew());
            Process(coins, CEXIO.AuthenticateNew());
            Process(coins, EXMO.AuthenticateNew());
            Process(coins, Exrates.AuthenticateNew());
            Process(coins, Liquid.AuthenticateNew());
            Process(coins, Bitso.AuthenticateNew());

            Console.WriteLine(DateTime.Now);
            foreach (var coin in coins) {
                var line = $"Current price for {coin.Name} on exchange {coin.Exchange} is {coin.Price}";
                Console.WriteLine(line);
            }
            Console.WriteLine();
        }

        private static void Process(List<Coin> someCoins, Exchange anExchange) {
            var exchangeCoins = anExchange.GetCoins();
            someCoins.AddRange(exchangeCoins);
        }
    }
}
