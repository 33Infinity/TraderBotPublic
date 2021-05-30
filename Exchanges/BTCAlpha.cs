using System.Collections.Generic;
using System.Linq;
using Trader.Models;
using Trader.Network.Requests;
using Trader.Utils;

namespace Trader.Exchanges {
    public class BTCAlpha : Exchange {
        private const string BASE_URL = "https://btc-alpha.com/api/v1";
        private const string EXCHANGE_NAME = "BTCAlpha";
        private static List<string> SupportedProductIds { get; } = new List<string> {"BTC_USD"};

        public static BTCAlpha AuthenticateNew() => new BTCAlpha();

        public override List<Coin> GetCoins() {
            var coins = new List<Coin>();
            foreach (var supportedProduct in SupportedProductIds) {
                var coin = new Coin();
                var name = supportedProduct.FirstStringFromSplit('_');
                coin.DisplayName = name;
                coin.Name = name;
                coin.Exchange = EXCHANGE_NAME;
                coin.Tradable = true;
                var exchangePrice = GetExchangePrices(supportedProduct);
                coin.Price = exchangePrice.price;
                coins.Add(coin);
            }
            return coins;
        }

        private string BuildExchangesUrl(string aProductId) => $"{BASE_URL}/{Endpoints.EXCHANGES}?{ParameterNames.PAIR}={aProductId}&{ParameterNames.ORDERING}=-id&{ParameterNames.LIMIT}=1";

        private Models.BTCAlpha.Exchanges GetExchangePrices(string aProductId) {
            var exchangeRequest = Request.CreateRequest(BuildExchangesUrl(aProductId), RequestMethods.GET);
            return Request.Get<List<Models.BTCAlpha.Exchanges>>(exchangeRequest).FirstOrDefault();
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