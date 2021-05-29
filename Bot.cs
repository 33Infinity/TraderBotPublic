using System;
using Trader.Exchanges;

namespace Trader
{
    public class Bot
    {
        static void Main(string[] args) {
            //var signature = Coinbase.GenerateSignature("1622246063.109", "GET", "/products", "", "oeDuC9OlFvxKq+26Ve4CIPgtjtqCZ2C/cHTFaxDjMJrT9zzI16Lk84mFwBPUnCemBLT1HO0vpf8Q044zg/tAyQ==");
            Process();
        }

        private static void Process() {
            var coinbasePro = CoinbasePro.AuthenticateNew();
            var coinbaseProCoins = coinbasePro.GetCoins();
        }
    }
}
