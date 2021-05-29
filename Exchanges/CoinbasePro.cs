using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Trader.Models;
using Trader.Models.CoinbasePro;
using Trader.Network.Requests;
using Trader.Storage;

namespace Trader.Exchanges {
    public class CoinbasePro : Exchange<CoinbasePro> {
        private static readonly List<string> SupportedProductIds = new List<string> { "BTC-USD" };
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
        private const string BASE_URL = "https://api.pro.coinbase.com";
        private const string PRODUCT_CACHE_KEY = "PRODUCT_CACHE_KEY";
        private const string EXCHANGE_NAME = "CoinbasePro";
        private string Key { get; set; }
        private string Secret { get; set; }
        private string Passphrase { get; set; }

        private CoinbasePro(string aKey, string aSecret, string aPassphrase) {
            Key = aKey;
            Secret = aSecret;
            Passphrase = aPassphrase;
        }
        public static CoinbasePro AuthenticateNew() {
            var auth = SqlHelper.Select<CoinbaseProAuth>().FirstOrDefault();
            if (auth != null) return new CoinbasePro(auth.Key, auth.Secret, auth.Passprase);
            var newAuth = new CoinbaseProAuth();
            Console.WriteLine("Enter Coinbase Key");
            newAuth.Key = Console.ReadLine();
            Console.WriteLine("Enter Coinbase Secret");
            newAuth.Secret = Console.ReadLine();
            Console.WriteLine("Enter Coinbase Passphrase");
            newAuth.Passprase = Console.ReadLine();
            SqlHelper.Insert(newAuth);
            return new CoinbasePro(newAuth.Key, newAuth.Secret, newAuth.Passprase);
        }
        private static string GenerateSignature(string aTimestamp, string aMethod, string aUrl, string aBody, string aSecret) =>
            GetHmacInHex(aSecret, aTimestamp + aMethod + aUrl + aBody);

        private static string GetHmacInHex(string aKey, string aStringOfData) {
            var hmacKey = Encoding.UTF8.GetBytes(aKey);
            var dataBytes = Encoding.UTF8.GetBytes(aStringOfData);
            using var hmac = new HMACSHA256(hmacKey);
            var sig = hmac.ComputeHash(dataBytes);
            return ByteToHexString(sig);
        }

        private static string ByteToHexString(IReadOnlyList<byte> someBytes) {
            var c = new char[someBytes.Count * 2];
            for (var i = 0; i < someBytes.Count; i++) {
                var b = someBytes[i] >> 4;
                c[i * 2] = (char) (87 + b + (((b - 10) >> 31) & -39));
                b = someBytes[i] & 0xF;
                c[i * 2 + 1] = (char) (87 + b + (((b - 10) >> 31) & -39));
            }
            return new string(c);
        }

        public override List<Coin> GetCoins() {
            var coins = new List<Coin>();
            var productRequest = Request.CreateRequest(BuildProductUrl, RequestMethods.GET);
            AddAuthHeaders(productRequest, $"/{Endpoints.PRODUCTS}");
            var products = Cache.GetIfAbsentSet(PRODUCT_CACHE_KEY, () => Request.Get<List<Product>>(productRequest), DateTime.Now.AddHours(1));
            foreach (var product in products) {
                if(!SupportedProductIds.Contains(product.id)) continue;
                var coin = new Coin {
                    Exchange = EXCHANGE_NAME,
                    Name = product.base_currency,
                    DisplayName = product.display_name,
                    Tradable = !product.trading_disabled
                };
                var productTicker = GetProductTicker(product.id);
                coin.Price = productTicker.price;
                coins.Add(coin);
            }
            return coins;
        }

        private Time GetTime() => Request.Get<Time>(Request.CreateRequest(BuildTimeUrl, RequestMethods.GET));

        private Ticker GetProductTicker(string aProductId) {
            var productTickerRequest = Request.CreateRequest(BuildProductTickerUrl(aProductId), RequestMethods.GET);
            AddAuthHeaders(productTickerRequest, $"/{Endpoints.PRODUCTS}/{aProductId}/{Endpoints.PRODUCT_TICKER}");
            return Request.Get<Ticker>(productTickerRequest);
        }

        private string BuildTimeUrl => $"{BASE_URL}/{Endpoints.TIME}";
        private string BuildProductUrl => $"{BASE_URL}/{Endpoints.PRODUCTS}";
        private string BuildProductTickerUrl(string aProductId) => $"{BASE_URL}/{Endpoints.PRODUCTS}/{aProductId}/{Endpoints.PRODUCT_TICKER}";

        private void AddAuthHeaders(WebRequest aRequest, string aPartialUrl, string aBody = "") {
            var time = GetTime();
            Request.AddHeader(aRequest, HeaderNames.CB_ACCESS_KEY, Key);
            Request.AddHeader(aRequest, HeaderNames.CB_ACCESS_PASSPHRASE, Passphrase);
            Request.AddHeader(aRequest, HeaderNames.CB_ACCESS_TIMESTAMP, time.epoch.ToString());
            Request.AddHeader(aRequest, HeaderNames.CB_ACCESS_SIGN, GenerateSignature(time.epoch.ToString(), aRequest.Method, aPartialUrl, aBody, Secret));
        }
    }
}