using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Trader.Models;
using Trader.Models.CoinbasePro;
using Trader.Models.CoinbasePro.Account;
using Trader.Models.CoinbasePro.Public;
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

        public override decimal GetCurrentBalance(string aCurrency) {
            var accounts = GetAccounts();
            var account = accounts.Find(eachAccount => eachAccount.currency == "USDC");
            return account?.balance.ToDecimal() ?? 0;
        }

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

        private string BuildProductTickerUrl(string aProductId) => $"{BASE_URL}/{Endpoints.PRODUCTS}/{aProductId}/{Endpoints.PRODUCT_TICKER}";

        private string BuildAccountsUrl() => $"{BASE_URL}/{Endpoints.ACCOUNTS}";

        private Ticker GetProductTicker(string aProductId) {
            var productTickerRequest = Request.CreateRequest(BuildProductTickerUrl(aProductId), RequestMethods.GET);
            return Request.Get<Ticker>(productTickerRequest);
        }

        private List<Account> GetAccounts() {
            var accountRequest = Request.CreateRequest(BuildAccountsUrl(), RequestMethods.GET);
            AddAuthHeaders(accountRequest, accountRequest.RequestUri.AbsolutePath);
            return Request.Get<List<Account>>(accountRequest);
        }

        private void AddAuthHeaders(WebRequest aRequest, string aPartialUrl, string aBody = "") {
            var time = (double) DateTimeOffset.Now.ToUnixTimeSeconds();
            Request.AddHeader(aRequest, HeaderNames.CB_ACCESS_KEY, Key);
            Request.AddHeader(aRequest, HeaderNames.CB_ACCESS_PASSPHRASE, Passphrase);
            Request.AddHeader(aRequest, HeaderNames.CB_ACCESS_TIMESTAMP, time.ToString());
            Request.AddHeader(aRequest, HeaderNames.CB_ACCESS_SIGN, ComputeSignature(aRequest.Method, Secret, time, aPartialUrl, aBody));
        }

        private static string ComputeSignature(
            string aMethod,
            string aSecret,
            double aTimestamp,
            string aPartialUrl,
            string aBody = "") {
            var convertedString = System.Convert.FromBase64String(aSecret);
            var prehash = aTimestamp.ToString("F0", CultureInfo.InvariantCulture) + aMethod.ToUpper() + aPartialUrl + aBody;
            return HashString(prehash, convertedString);
        }

        private static string HashString(string aHash, byte[] aSecret) {
            var bytes = Encoding.UTF8.GetBytes(aHash);
            using var hmaccsha = new HMACSHA256(aSecret);
            return System.Convert.ToBase64String(hmaccsha.ComputeHash(bytes));
        }

        private static class Endpoints {
            public const string ACCOUNTS = "accounts";
            public const string TIME = "time";
            public const string PRODUCTS = "products";
            public const string PRODUCT_TICKER = "ticker";
        }
    }
}