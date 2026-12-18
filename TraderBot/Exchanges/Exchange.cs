using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Trader.Models;
using Trader.Static;
using Trader.Storage;
using BusinessObjects;

namespace Trader.Exchanges {
    public abstract class Exchange {
        public abstract string Name { get; }
        public virtual List<Address> Addresses { get; }
        public virtual bool IsCrypto => true;

        public async virtual Task<CandlestickChartBO> GetCandleStickData(string aSymbol, DateTime? aStartTime, int anIntervalInMinutes, int aPrecision) => null;
        public async virtual Task GetCandlesAsync(string instrument, string granularity = "H1", int count = 25) { }
        public virtual List<string> GetSymbols() => null;
        public async virtual Task<List<CandlestickBO>> GetCandleSticks(string aSymbol, DateTime? aStartTime, int anIntervalInMinutes, int aPrecision) => null;
        public virtual Task<bool> CancelOrder(string aSymbol, int anOrderId) => Task.FromResult(false);
        public virtual Task<string> GetTime() => Task.FromResult("");

        public virtual Dictionary<string, string> CurrencyPairs =>
            new Dictionary<string, string> {
                {CurrencyPairKeys.BTC_USDC, "BTC_USDC"},
                {CurrencyPairKeys.ETH_BTC, "ETH_BTC"},
                {CurrencyPairKeys.LTC_BTC, "LTC_BTC"},
                {CurrencyPairKeys.LTC_ETH, "LTC_ETH"},
                {CurrencyPairKeys.XLM_BTC, "XLM_BTC"},
                {CurrencyPairKeys.XLM_ETH, "XLM_ETH"},
                {CurrencyPairKeys.BNBBTC, "BNBBTC"},
                {CurrencyPairKeys.USDCBNB, "USDCBNB"},
                {CurrencyPairKeys.BTCUSDC, "BTCUSDC"},
            };

        public virtual Task<List<Coin>> GetCoins() => Task.FromResult<List<Coin>>(null);

        public virtual string GetDepositAddress(string aCurrencyType) => Addresses.Find(eachAddress => eachAddress.Currency == aCurrencyType)?.Location;

        public abstract Task<decimal> GetCurrentBalance(string aCurrency);

        public abstract Task<decimal> GetSymbolPrice(string aSymbol, int anInterval);
        public virtual Task<List<Stock>> GetSymbolPrices(List<string> someSymbols, DateTime aDateTime) => Task.FromResult<List<Stock>>(null);

        public abstract Task<bool> Convert(string aFromCurrency, string aToCurrency, decimal anAmount, Guid anActionId, bool isBuy, bool isTestMode, int aPrecision, int retryAttempt = 0);

        public virtual Task<Transfer> Transfer(Transfer aTransfer, Exchange anExchange) => Task.FromResult<Transfer>(null);

        public virtual async Task<List<TriangularPair>> GetTriangularPairs() => new List<TriangularPair>();
        public virtual async Task Stream() { }

        protected void StoreConversion(long aConversionId, string aFromCurrency, string aToCurrency, decimal anAmount, Guid anActionId, string aRequest, string aResponse) {
            var conversion = new Conversion {
                ConversionId = aConversionId,
                FromCurrencyType = aFromCurrency,
                ToCurrencyType = aToCurrency,
                Amount = anAmount,
                ActionId = anActionId,
                Request = aRequest,
                Response = aResponse,
                DateString = DateTime.Now.ToString("MM/dd/yyyy HH:mm:ss")
            };
            SqlHelper.Insert(conversion);
        }

        protected Transfer StoreTransfer(Transfer anOriginal, string aTransferId, decimal anEndingAmount, string aFee) {
            var transfer = (Transfer) anOriginal.Shallowcopy();
            transfer.TransferId = aTransferId;
            transfer.EndingAmount = anEndingAmount;
            transfer.Fee = aFee;
            return transfer;
        }
    }
}