using System.Collections.Generic;
using Trader.Models;

namespace Trader.Exchanges {
    public abstract class Exchange {
        public abstract List<Coin> GetCoins();

        public virtual string GetDepositAddress(string aCurrencyType) => Addresses.Find(eachAddress => eachAddress.Currency == aCurrencyType)?.Location;

        public abstract string Name { get; }
        public abstract List<Address> Addresses { get; }

        public abstract decimal GetCurrentBalance(string aCurrency);

        public abstract bool Convert(string aFromCurrency, string aToCurrency);

        public abstract bool Transfer(string aPotentialTransferToExchange, string aPotentialTransferCurrencyType, in decimal aPotentialTransferStartingAmount, Exchange anExchange);
    }
}