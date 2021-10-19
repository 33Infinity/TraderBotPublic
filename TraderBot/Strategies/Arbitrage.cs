using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Trader.Exchanges;
using Trader.Models;
using Trader.Storage;

namespace Trader.Strategies {
    public class Arbitrage : Strategy {
        public override async Task Start(string aSymbol) {
            while (true) {
                await Process();
                Thread.Sleep(5000);
            }
        }

        private static async Task Process() {
            var exchanges = new List<Exchange>();
            InitializeExchanges(exchanges);
            var coins = new List<Coin>();
            PopulateCoins(coins, exchanges);
            var lastTransfer = GetLastTransfer();
            var transferToPerform = await GetBestPotentialTransfer(lastTransfer, exchanges, coins);
            if (transferToPerform == null) return;
            var currentExchange = exchanges.Find(eachExchange => eachExchange.Name == transferToPerform.FromExchange);
            if (transferToPerform.LowToHigh) {
                var successfulConvert = await Convert("USD", transferToPerform.CurrencyType, currentExchange, transferToPerform.StartingAmount);
                if (!successfulConvert) return;
                var converted = false;
                if (!await Transfer(transferToPerform, exchanges)) {
                    while (!converted)
                        converted = await Convert(transferToPerform.CurrencyType, "USD", currentExchange, transferToPerform.StartingAmount);
                    return;
                }
                currentExchange = exchanges.Find(eachExchange => eachExchange.Name == transferToPerform.ToExchange);
                while (!converted)
                    converted = await Convert(transferToPerform.CurrencyType, "USD", currentExchange, transferToPerform.StartingAmount);
            } else {
                if (!await Transfer(transferToPerform, exchanges)) return;
                if (!await Convert("USD", transferToPerform.CurrencyType, currentExchange, transferToPerform.StartingAmount)) return;
                var transferBack = await GetReverseTransfer(transferToPerform, exchanges);
                var converted = false;
                if (!await Transfer(transferBack, exchanges)) {
                    while (!converted)
                        converted = await Convert(transferToPerform.CurrencyType, "USD", currentExchange, transferToPerform.StartingAmount);
                    return;
                }
                while (!converted)
                    converted = await Convert(transferBack.CurrencyType, "USD", currentExchange, transferToPerform.StartingAmount);
            }
        }

        private static void InitializeExchanges(List<Exchange> someExchanges) {
            someExchanges.Add(CoinbasePro.AuthenticateNew());
            someExchanges.Add(Bitmart.AuthenticateNew());
        }

        private static Transfer GetLastTransfer() => SqlHelper.SelectTopX<Transfer>(1).FirstOrDefault();

        private static async Task<Transfer> GetBestPotentialTransfer(Transfer aLastTransfer, List<Exchange> someExchanges, List<Coin> someCoins) {
            var bestTransfer = new Transfer();
            var currentExchange = someExchanges.Find(eachExchange => eachExchange.Name == (aLastTransfer == null ? Globals.DEFAULT_EXCHANGE_NAME : aLastTransfer.ToExchange));
            var currentCoin = someCoins.Find(eachCoin => eachCoin.Exchange == (aLastTransfer == null ? Globals.DEFAULT_EXCHANGE_NAME : aLastTransfer.ToExchange));
            if (currentCoin == null || currentExchange == null) return null;
            var coins = someCoins.FindAll(eachCoin => aLastTransfer == null ? eachCoin.Exchange != Globals.DEFAULT_EXCHANGE_NAME : eachCoin.Exchange != aLastTransfer.ToExchange).ToList();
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
                bestTransfer.StartingAmount = await currentExchange.GetCurrentBalance(Globals.STATIC_CURRENCY);
                return bestTransfer.StartingAmount > 0 ? bestTransfer : null;
            }
            if (currentCoin.Price < leastExpensiveCoin.Price) {
                bestTransfer.ToExchange = mostExpensiveCoin.Exchange;
                bestTransfer.LowToHigh = true;
                bestTransfer.CurrencyType = Globals.BITCOIN_CURRENCY;
                bestTransfer.StartingAmount = await currentExchange.GetCurrentBalance(Globals.BITCOIN_CURRENCY);
                return bestTransfer.StartingAmount > 0 ? bestTransfer : null;
            }
            if (mostExpensiveDiff > leastExpensiveDiff) {
                bestTransfer.ToExchange = mostExpensiveCoin.Exchange;
                bestTransfer.LowToHigh = true;
                bestTransfer.CurrencyType = Globals.BITCOIN_CURRENCY;
                bestTransfer.StartingAmount = await currentExchange.GetCurrentBalance(Globals.BITCOIN_CURRENCY);
                return bestTransfer.StartingAmount > 0 ? bestTransfer : null;
            }
            bestTransfer.ToExchange = leastExpensiveCoin.Exchange;
            bestTransfer.LowToHigh = false;
            bestTransfer.CurrencyType = Globals.STATIC_CURRENCY;
            bestTransfer.StartingAmount = await currentExchange.GetCurrentBalance(Globals.STATIC_CURRENCY);
            return bestTransfer.StartingAmount > 0 ? bestTransfer : null;
        }

        private static Coin GetMostExpensiveCoin(List<Coin> someCoins) => someCoins.Aggregate((aCoin1, aCoin2) => aCoin1.Price > aCoin2.Price ? aCoin1 : aCoin2);

        private static Coin GetLeastExpensiveCoin(List<Coin> someCoins) => someCoins.Aggregate((aCoin1, aCoin2) => aCoin1.Price < aCoin2.Price ? aCoin1 : aCoin2);

        private static async Task<Transfer> GetReverseTransfer(Transfer aLastTransfer, List<Exchange> someExchanges) {
            var currentExchange = someExchanges.Find(eachExchange => eachExchange.Name == aLastTransfer.ToExchange);
            if (currentExchange == null) return null;
            var reverseTransfer = new Transfer {
                FromExchange = aLastTransfer.ToExchange,
                ToExchange = aLastTransfer.FromExchange,
                ReverseTransfer = true,
                StartingAmount = await currentExchange.GetCurrentBalance(Globals.STATIC_CURRENCY)
            };
            return reverseTransfer.StartingAmount > 0 ? reverseTransfer : null;
        }

        private static async Task<bool> Transfer(Transfer aPotentialTransfer, List<Exchange> someExchanges) {
            var currentExchange = someExchanges.Find(eachExchange => eachExchange.Name == aPotentialTransfer.FromExchange);
            var toExchange = someExchanges.Find(eachExchange => eachExchange.Name == aPotentialTransfer.ToExchange);
            if (currentExchange == null || toExchange == null) return false;
            var transfer = await currentExchange.Transfer(aPotentialTransfer, toExchange);
            return transfer != null && ConfirmTransfer(transfer);
        }

        private static bool ConfirmTransfer(Transfer aTransferToConfirm) => true;

        private static async Task<bool> Convert(string aFromCurrency, string aToCurrency, Exchange anExchange, decimal anAmount) => await anExchange.Convert(aFromCurrency, aToCurrency, anAmount, new Guid(), true, false, 0);
    }
}