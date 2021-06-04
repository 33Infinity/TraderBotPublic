using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using Trader.Models;
using Trader.Models.CoinbasePro;
using Trader.Network.Requests;
using Trader.Storage;
using Trader.Utils;

namespace Trader.Exchanges {
    public sealed class CoinbasePro : CoinbaseParent {
        private const string BASE_URL = "https://api.pro.coinbase.com";
        private const string PRODUCT_CACHE_KEY = "PRODUCT_CACHE_KEY";
        private const string EXCHANGE_NAME = "CoinbasePro";
        public override string Name => EXCHANGE_NAME;
        private string Passphrase { get; }

        private string BuildTimeUrl => $"{BASE_URL}/{Endpoints.TIME}";
        private string BuildProductUrl => $"{BASE_URL}/{Endpoints.PRODUCTS}";

        private CoinbasePro(string aKey, string aSecret, string aPassphrase) {
            Key = aKey;
            Secret = aSecret;
            Passphrase = aPassphrase;
        }

        public override decimal GetCurrentBalance(string aCurrency) => throw new NotImplementedException();

        public override bool Convert(string aFromCurrency, string aToCurrency) => throw new NotImplementedException();

        public override bool Transfer(string aPotentialTransferToExchange, string aPotentialTransferCurrencyType, in decimal aPotentialTransferStartingAmount) => throw new NotImplementedException();

        public static CoinbasePro AuthenticateNew() {
            var auth = SqlHelper.Select<CoinbaseProAuth>().FirstOrDefault();
            if (auth != null) return new CoinbasePro(auth.Key, auth.Secret, auth.Passprase);
            var newAuth = new CoinbaseProAuth();
            Console.WriteLine("Enter Coinbase Pro Key");
            newAuth.Key = Console.ReadLine();
            Console.WriteLine("Enter Coinbase Pro Secret");
            newAuth.Secret = Console.ReadLine();
            Console.WriteLine("Enter Coinbase Pro Passphrase");
            newAuth.Passprase = Console.ReadLine();
            SqlHelper.Insert(newAuth);
            return new CoinbasePro(newAuth.Key, newAuth.Secret, newAuth.Passprase);
        }

        public override List<Coin> GetCoins() {
            var coins = new List<Coin>();
            var productRequest = Request.CreateRequest(BuildProductUrl, RequestMethods.GET);
            AddAuthHeaders(productRequest, $"/{Endpoints.PRODUCTS}");
            var products = Cache.GetIfAbsentSet(PRODUCT_CACHE_KEY, () => Request.Get<List<Product>>(productRequest), DateTime.Now.AddHours(1));
            foreach (var product in products) {
                if (!SupportedProductIds.Contains(product.id)) continue;
                var coin = new Coin {
                    Exchange = EXCHANGE_NAME,
                    Name = product.base_currency,
                    DisplayName = product.display_name,
                    Tradable = !product.trading_disabled
                };
                var productTicker = GetProductTicker(product.id);
                coin.Price = productTicker.price.ToDecimal();
                coins.Add(coin);
            }
            return coins;
        }

        public override string GetDepositAddress() => throw new NotImplementedException();

        private Ticker GetProductTicker(string aProductId) {
            var productTickerRequest = Request.CreateRequest(BuildProductTickerUrl(aProductId), RequestMethods.GET);
            AddAuthHeaders(productTickerRequest, $"/{Endpoints.PRODUCTS}/{aProductId}/{Endpoints.PRODUCT_TICKER}");
            return Request.Get<Ticker>(productTickerRequest);
        }

        private string BuildProductTickerUrl(string aProductId) => $"{BASE_URL}/{Endpoints.PRODUCTS}/{aProductId}/{Endpoints.PRODUCT_TICKER}";

        private void AddAuthHeaders(WebRequest aRequest, string aPartialUrl, string aBody = "") {
            var time = GetTime(BuildTimeUrl);
            Request.AddHeader(aRequest, HeaderNames.CB_ACCESS_KEY, Key);
            Request.AddHeader(aRequest, HeaderNames.CB_ACCESS_PASSPHRASE, Passphrase);
            Request.AddHeader(aRequest, HeaderNames.CB_ACCESS_TIMESTAMP, time.epoch.ToString());
            Request.AddHeader(aRequest, HeaderNames.CB_ACCESS_SIGN, GenerateSignature(time.epoch.ToString(), aRequest.Method, aPartialUrl, aBody, Secret));
        }

        private static class HeaderNames {
            public const string CB_ACCESS_KEY = "CB_ACCESS_KEY";
            public const string CB_ACCESS_SIGN = "CB_ACCESS_SIGN";
            public const string CB_ACCESS_TIMESTAMP = "CB_ACCESS_TIMESTAMP";
            public const string CB_ACCESS_PASSPHRASE = "CB_ACCESS_PASSPHRASE";
        }

        private static class Endpoints {
            public const string TIME = "time";
            public const string PRODUCTS = "products";
            public const string PRODUCT_TICKER = "ticker";
        }
    }
}