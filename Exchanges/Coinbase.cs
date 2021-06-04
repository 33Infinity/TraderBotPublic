using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using Trader.Models;
using Trader.Models.Coinbase;
using Trader.Models.Coinbase.Account;
using Trader.Network.Requests;
using Trader.Storage;
using Trader.Utils;

namespace Trader.Exchanges {
    public sealed class Coinbase : CoinbaseParent {
        private const string BASE_URL = "https://api.coinbase.com/v2";
        private const string PRO_BASE_URL = "https://api.pro.coinbase.com";
        private const string EXCHANGE_NAME = "Coinbase";

        private static readonly Dictionary<string, string> MappedCurrencies = new Dictionary<string, string> {{"USD", "USDC"}};
        public override string Name => EXCHANGE_NAME;
        private string BuildTimeUrl => $"{PRO_BASE_URL}/{Endpoints.TIME}";

        private Coinbase(string aKey, string aSecret) {
            Key = aKey;
            Secret = aSecret;
        }

        public override decimal GetCurrentBalance(string aCurrency) {
            var currency = aCurrency;
            if (MappedCurrencies.ContainsKey(aCurrency)) currency = MappedCurrencies[aCurrency];
            var account = GetAccountForCurrencyType(currency);
            return account?.data.balance.amount.ToDecimal() ?? 0;
        }

        public override bool Convert(string aFromCurrency, string aToCurrency) => throw new NotImplementedException();

        public override bool Transfer(string aPotentialTransferToExchange, string aPotentialTransferCurrencyType, in decimal aPotentialTransferStartingAmount) => throw new NotImplementedException();

        public static Coinbase AuthenticateNew() {
            var auth = SqlHelper.Select<CoinbaseAuth>().FirstOrDefault();
            if (auth != null) return new Coinbase(auth.Key, auth.Secret);
            var newAuth = new CoinbaseAuth();
            Console.WriteLine("Enter Coinbase Key");
            newAuth.Key = Console.ReadLine();
            Console.WriteLine("Enter Coinbase Secret");
            newAuth.Secret = Console.ReadLine();
            SqlHelper.Insert(newAuth);
            return new Coinbase(newAuth.Key, newAuth.Secret);
        }

        public override List<Coin> GetCoins() {
            var coins = new List<Coin>();
            foreach (var supportedProduct in SupportedProductIds) {
                var coin = new Coin();
                var name = supportedProduct.FirstStringFromSplit('-');
                coin.DisplayName = name;
                coin.Name = name;
                coin.Exchange = EXCHANGE_NAME;
                coin.Tradable = true;
                var spotPrice = GetSpotPrice(supportedProduct);
                coin.Price = spotPrice.data.amount.ToDecimal();
                coins.Add(coin);
            }
            return coins;
        }

        public override string GetDepositAddress() => throw new NotImplementedException();

        private string BuildSpotPriceUrl(string aProductId) => $"{BASE_URL}/{Endpoints.PRICES}/{aProductId}/{Endpoints.SPOT}";

        private string BuildAccountBalanceUrl(string aCurrencyType) => $"{BASE_URL}/{Endpoints.ACCOUNTS}/{aCurrencyType}";

        private SpotPrice GetSpotPrice(string aProductId) {
            var spotPriceRequest = Request.CreateRequest(BuildSpotPriceUrl(aProductId), RequestMethods.GET);
            return Request.Get<SpotPrice>(spotPriceRequest);
        }

        private Account GetAccountForCurrencyType(string aCurrencyType) {
            var accountRequest = Request.CreateRequest(BuildAccountBalanceUrl(aCurrencyType), RequestMethods.GET);
            AddAuthHeaders(accountRequest, $"/v2/{Endpoints.ACCOUNTS}/{aCurrencyType}");
            return Request.Get<Account>(accountRequest);
        }

        private void AddAuthHeaders(WebRequest aRequest, string aPartialUrl, string aBody = "") {
            var time = ((int) GetTime(BuildTimeUrl).epoch).ToString();
            Request.AddHeader(aRequest, HeaderNames.CB_ACCESS_KEY, Key);
            Request.AddHeader(aRequest, HeaderNames.CB_ACCESS_TIMESTAMP, time);
            Request.AddHeader(aRequest, HeaderNames.CB_ACCESS_SIGN, GenerateSignature(time, aRequest.Method, aPartialUrl, aBody, Secret));
        }

        private static class HeaderNames {
            public const string CB_ACCESS_KEY = "CB-ACCESS-KEY";
            public const string CB_ACCESS_SIGN = "CB-ACCESS-SIGN";
            public const string CB_ACCESS_TIMESTAMP = "CB-ACCESS-TIMESTAMP";
        }

        private static class Endpoints {
            public const string ACCOUNTS = "accounts";
            public const string PRICES = "prices";
            public const string SPOT = "spot";
            public const string TIME = "time";
        }
    }
}