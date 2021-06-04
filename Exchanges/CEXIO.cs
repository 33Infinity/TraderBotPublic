using System.Collections.Generic;
using Trader.Models;
using Trader.Models.CEXIO;
using Trader.Network.Requests;
using Trader.Utils;

namespace Trader.Exchanges {
    public class CEXIO : Exchange {
        private const string BASE_URL = "https://cex.io/api";
        private const string EXCHANGE_NAME = "CEXIO";
        public override string Name => EXCHANGE_NAME;

        public override decimal GetCurrentBalance(string aCurrency) => throw new System.NotImplementedException();

        public override bool Convert(string aFromCurrency, string aToCurrency) => throw new System.NotImplementedException();

        public override bool Transfer(string aPotentialTransferToExchange, string aPotentialTransferCurrencyType, in decimal aPotentialTransferStartingAmount) => throw new System.NotImplementedException();

        private static List<string> SupportedProductIds { get; } = new List<string> {"BTC"};

        public static CEXIO AuthenticateNew() => new CEXIO();

        public override List<Coin> GetCoins() {
            var coins = new List<Coin>();
            foreach (var supportedProduct in SupportedProductIds) {
                var coin = new Coin();
                coin.DisplayName = supportedProduct;
                coin.Name = supportedProduct;
                coin.Exchange = EXCHANGE_NAME;
                coin.Tradable = true;
                var lastPrice = GetLastPrice(supportedProduct);
                coin.Price = lastPrice.lprice.ToDecimal();
                coins.Add(coin);
            }
            return coins;
        }

        public override string GetDepositAddress() => throw new System.NotImplementedException();

        private string BuildLastPriceUrl(string aProductId) => $"{BASE_URL}/{Endpoints.LAST_PRICE}/{aProductId}/{Endpoints.USD}";

        private LastPrice GetLastPrice(string aProductId) {
            var lastPriceRequest = Request.CreateRequest(BuildLastPriceUrl(aProductId), RequestMethods.GET);
            return Request.Get<LastPrice>(lastPriceRequest);
        }

        private static class Endpoints {
            public const string LAST_PRICE = "last_price";
            public const string USD = "USD";
        }
    }
}