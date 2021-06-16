using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using Trader.Exchanges;
using Trader.Models;
using Trader.Storage;
using Trader.Utils;
using static Trader.Storage.SqlHelper;

namespace Trader {
    public class Bot {
        
        private static void Main(string[] args) {
            var blah = "123";
            var test = "{\"category\":\"Cancellation Notification\",\"unique_args\":{\"ReservationId\":\"" + blah + "\", \"AmountRefunded\":\"" + blah + "\", \"RewardsRefunded\":\"" + blah + "\"}}";
            //var bitmart = Bitmart.AuthenticateNew();
            //var balance = bitmart.GetCurrentBalance("USDC");
            while (!Console.KeyAvailable)
            {
                Process();
                Thread.Sleep(5000);
            }
            //var transfer = new Transfer();
            //transfer.TransferId = "1";
            //transfer.FromExchange = "CoinbasePro";
            //transfer.ToExchange = "Bitmart";
            //transfer.StartingAmount = (decimal)115.86;
            //transfer.EndingAmount = (decimal) 115.14;
            //transfer.CurrencyType = "USDC";
            //transfer.Fee = "72";
            //SqlHelper.Insert(transfer);
            //var exchange = Bitmart.AuthenticateNew();
            //exchange.GetDepositAddress("USDC");
        }

        private static void Process() {
            var exchanges = new List<Exchange>();
            InitializeExchanges(exchanges);
            var coins = new List<Coin>();
            PopulateCoins(coins, exchanges);
            var lastTransfer = GetLastTransfer();
            var transferToPerform = GetBestPotentialTransfer(lastTransfer, exchanges, coins);
            if (transferToPerform == null) return;
            var currentExchange = exchanges.Find(eachExchange => eachExchange.Name == transferToPerform.FromExchange);
            if (transferToPerform.LowToHigh) {
                if (!Convert("USD", transferToPerform.CurrencyType, currentExchange, transferToPerform.StartingAmount)) return;
                var converted = false;
                if (!Transfer(transferToPerform, exchanges)) {
                    while (!converted)
                        converted = Convert(transferToPerform.CurrencyType, "USD", currentExchange, transferToPerform.StartingAmount);
                    return;
                }
                currentExchange = exchanges.Find(eachExchange => eachExchange.Name == transferToPerform.ToExchange);
                while (!converted)
                    converted = Convert(transferToPerform.CurrencyType, "USD", currentExchange, transferToPerform.StartingAmount);
            } else {
                if (!Transfer(transferToPerform, exchanges)) return;
                if (!Convert("USD", transferToPerform.CurrencyType, currentExchange, transferToPerform.StartingAmount)) return;
                var transferBack = GetReverseTransfer(transferToPerform, exchanges);
                var converted = false;
                if (!Transfer(transferBack, exchanges)) {
                    while (!converted)
                        converted = Convert(transferToPerform.CurrencyType, "USD", currentExchange, transferToPerform.StartingAmount);
                    return;
                }
                while (!converted)
                    converted = Convert(transferBack.CurrencyType, "USD", currentExchange, transferToPerform.StartingAmount);
            }
        }

        private static void InitializeExchanges(List<Exchange> someExchanges) {
            someExchanges.Add(CoinbasePro.AuthenticateNew());
            someExchanges.Add(Bitmart.AuthenticateNew());
        }

        private static void PopulateCoins(List<Coin> someCoins, List<Exchange> someExchanges) {
            foreach (var exchange in someExchanges) someCoins.AddRange(exchange.GetCoins());
        }

        private static Transfer GetLastTransfer() => SelectTopX<Transfer>(1).FirstOrDefault();

        private static Transfer GetBestPotentialTransfer(Transfer aLastTransfer, List<Exchange> someExchanges, List<Coin> someCoins) {
            var bestTransfer = new Transfer();
            var currentExchange = someExchanges.Find(eachExchange => eachExchange.Name == (aLastTransfer == null ? Globals.DEFAULT_EXCHANGE_NAME : aLastTransfer.ToExchange));
            var currentCoin = someCoins.Find(eachCoin => eachCoin.Exchange == (aLastTransfer == null ? Globals.DEFAULT_EXCHANGE_NAME : aLastTransfer.ToExchange));
            if (currentCoin == null || currentExchange == null) return null;
            var coins = someCoins.FindAll(eachCoin => aLastTransfer==null ? eachCoin.Exchange != Globals.DEFAULT_EXCHANGE_NAME : eachCoin.Exchange != aLastTransfer.ToExchange).ToList();
            bestTransfer.FromExchange = currentExchange.Name;
            var mostExpensiveCoin = GetMostExpensiveCoin(coins);
            var leastExpensiveCoin = GetLeastExpensiveCoin(coins);
            var mostExpensiveDiff = Math.Abs(currentCoin.Price - mostExpensiveCoin.Price);
            var leastExpensiveDiff = Math.Abs(currentCoin.Price - leastExpensiveCoin.Price);
            if (Globals.TRADE_THRESHOLD > mostExpensiveDiff && Globals.TRADE_THRESHOLD > leastExpensiveDiff) return null;
            if (currentCoin.Price > mostExpensiveCoin.Price) {
                bestTransfer.ToExchange = leastExpensiveCoin.Exchange;
                bestTransfer.LowToHigh = false;
                bestTransfer.CurrencyType = Globals.STATIC_CURRENCY;
                bestTransfer.StartingAmount = currentExchange.GetCurrentBalance(Globals.STATIC_CURRENCY);
                return bestTransfer.StartingAmount > 0 ? bestTransfer : null;
            }
            if (currentCoin.Price < leastExpensiveCoin.Price) {
                bestTransfer.ToExchange = mostExpensiveCoin.Exchange;
                bestTransfer.LowToHigh = true;
                bestTransfer.CurrencyType = Globals.BITCOIN_CURRENCY;
                bestTransfer.StartingAmount = currentExchange.GetCurrentBalance(Globals.BITCOIN_CURRENCY);
                return bestTransfer.StartingAmount > 0 ? bestTransfer : null;
            }
            if (mostExpensiveDiff > leastExpensiveDiff) {
                bestTransfer.ToExchange = mostExpensiveCoin.Exchange;
                bestTransfer.LowToHigh = true;
                bestTransfer.CurrencyType = Globals.BITCOIN_CURRENCY;
                bestTransfer.StartingAmount = currentExchange.GetCurrentBalance(Globals.BITCOIN_CURRENCY);
                return bestTransfer.StartingAmount > 0 ? bestTransfer : null;
            }
            bestTransfer.ToExchange = leastExpensiveCoin.Exchange;
            bestTransfer.LowToHigh = false;
            bestTransfer.CurrencyType = Globals.STATIC_CURRENCY;
            bestTransfer.StartingAmount = currentExchange.GetCurrentBalance(Globals.STATIC_CURRENCY);
            return bestTransfer.StartingAmount > 0 ? bestTransfer : null;
        }

        private static Coin GetMostExpensiveCoin(List<Coin> someCoins) => someCoins.Aggregate((aCoin1, aCoin2) => aCoin1.Price > aCoin2.Price ? aCoin1 : aCoin2);

        private static Coin GetLeastExpensiveCoin(List<Coin> someCoins) => someCoins.Aggregate((aCoin1, aCoin2) => aCoin1.Price < aCoin2.Price ? aCoin1 : aCoin2);

        private static Transfer GetReverseTransfer(Transfer aLastTransfer, List<Exchange> someExchanges) {
            var currentExchange = someExchanges.Find(eachExchange => eachExchange.Name == aLastTransfer.ToExchange);
            if (currentExchange == null) return null;
            var reverseTransfer = new Transfer {
                FromExchange = aLastTransfer.ToExchange,
                ToExchange = aLastTransfer.FromExchange,
                ReverseTransfer = true,
                StartingAmount = currentExchange.GetCurrentBalance(Globals.STATIC_CURRENCY)
            };
            return reverseTransfer.StartingAmount > 0 ? reverseTransfer : null;
        }

        private static bool Transfer(Transfer aPotentialTransfer, List<Exchange> someExchanges) {
            var currentExchange = someExchanges.Find(eachExchange => eachExchange.Name == aPotentialTransfer.FromExchange);
            var toExchange = someExchanges.Find(eachExchange => eachExchange.Name == aPotentialTransfer.ToExchange);
            if (currentExchange == null || toExchange == null) return false;
            var transfer = currentExchange.Transfer(aPotentialTransfer, toExchange);
            return transfer != null && ConfirmTransfer(transfer);
        }

        private static bool ConfirmTransfer(Transfer aTransferToConfirm) {
            return true;
        }
        private static bool Convert(string aFromCurrency, string aToCurrency, Exchange anExchange, decimal anAmount) => anExchange.Convert(aFromCurrency, aToCurrency, anAmount);
    }
}