using System.Collections.Generic;
using Trader.Models;
using Trader.Storage;

namespace Trader.Exchanges {
    public abstract class Exchange {
        public abstract string Name { get; }
        public abstract List<Address> Addresses { get; }

        public abstract List<Coin> GetCoins();

        public virtual string GetDepositAddress(string aCurrencyType) => Addresses.Find(eachAddress => eachAddress.Currency == aCurrencyType)?.Location;

        public abstract decimal GetCurrentBalance(string aCurrency);

        public abstract bool Convert(string aFromCurrency, string aToCurrency, decimal anAmount);

        public abstract Transfer Transfer(Transfer aTransfer, Exchange anExchange);

        protected void StoreConversion(string aConversionId, string aFromCurrency, string aToCurrency, decimal anAmount) {
            var conversion = new Conversion {
                ConversionId = aConversionId,
                FromCurrencyType = aFromCurrency,
                ToCurrencyType = aToCurrency,
                Amount = anAmount
            };
            SqlHelper.Insert(conversion);
        }

        protected Transfer StoreTransfer(Transfer aTransfer, string aTransferId, decimal anEndingAmount, string aFee) {
            var transfer = (Transfer) aTransfer.Shallowcopy();
            transfer.TransferId = aTransferId;
            transfer.EndingAmount = anEndingAmount;
            transfer.Fee = aFee;
            return transfer;
        }
    }
}