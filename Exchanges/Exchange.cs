using System.Collections.Generic;
using Trader.Models;

namespace Trader.Exchanges {
    public abstract class Exchange {
        public abstract List<Coin> GetCoins();

        public abstract string GetDepositAddress();

        public abstract string Name { get; }

        public abstract decimal GetCurrentBalance(string aCurrency);

        public abstract bool Convert(string aFromCurrency, string aToCurrency);

        public abstract bool Transfer(string aPotentialTransferToExchange, string aPotentialTransferCurrencyType, in decimal aPotentialTransferStartingAmount);
    }
}