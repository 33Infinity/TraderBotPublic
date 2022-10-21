using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Trader.Models;
using Trader.Network.Requests;
using Trader.Utils;

namespace Trader.Exchanges {
    public class BTCAlpha : Exchange {
        private const string BASE_URL = "https://btc-alpha.com/api/v1";
        private const string EXCHANGE_NAME = "BTCAlpha";

        public override string Name => EXCHANGE_NAME;
        public override List<Address> Addresses { get; }

        public override Task<decimal> GetCurrentBalance(string aCurrency) => throw new System.NotImplementedException();

        public override Task<decimal> GetSymbolPrice(string aSymbol, int anInterval) => throw new NotImplementedException();

        public override Task<bool> Convert(string aFromCurrency, string aToCurrency, decimal anAmount, Guid anActionId, bool isBuy, bool isTestMode, int aPrecision, int retryAttempt = 0) => throw new System.NotImplementedException();

        public override Task<Transfer> Transfer(Transfer aTransfer, Exchange anExchange) => throw new System.NotImplementedException();

        private static List<string> SupportedProductIds { get; } = new List<string> {"BTC_USD"};

        public static BTCAlpha AuthenticateNew() => new BTCAlpha();

        public override async Task<List<Coin>> GetCoins() {
            var coins = new List<Coin>();
            foreach (var supportedProduct in SupportedProductIds) {
                var coin = new Coin();
                var name = supportedProduct.FirstStringFromSplit('_');
                coin.DisplayName = name;
                coin.Name = name;
                coin.Exchange = EXCHANGE_NAME;
                coin.Tradable = true;
                var exchangePrice = await GetExchangePrices(supportedProduct);
                coin.Price = exchangePrice.price.ToDecimal();
                coins.Add(coin);
            }
            return coins;
        }

        public override string GetDepositAddress(string aCurrencyType) => throw new System.NotImplementedException();

        private string BuildExchangesUrl(string aProductId) => $"{BASE_URL}/{Endpoints.EXCHANGES}?{ParameterNames.PAIR}={aProductId}&{ParameterNames.ORDERING}=-id&{ParameterNames.LIMIT}=1";

        private async Task<Models.BTCAlpha.Exchanges> GetExchangePrices(string aProductId) {
            var exchangeRequest = Request.CreateRequestWithAgent(BuildExchangesUrl(aProductId), RequestMethods.GET);
            var exchanges = await Request.Get<List<Models.BTCAlpha.Exchanges>>(exchangeRequest);
            return exchanges.FirstOrDefault();
        }

        private static class Endpoints {
            public const string EXCHANGES = "exchanges";
        }

        private static class ParameterNames {
            public const string PAIR = "pair";
            public const string ORDERING = "ordering";
            public const string LIMIT = "limit";
        }
    }
}