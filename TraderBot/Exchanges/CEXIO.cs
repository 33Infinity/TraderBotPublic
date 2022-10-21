using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Trader.Models;
using Trader.Models.CEXIO;
using Trader.Models.Coinbase;
using Trader.Network.Requests;
using Trader.Storage;
using Trader.Utils;

namespace Trader.Exchanges {
    public class CEXIO : Exchange {
        private const string BASE_URL = "https://cex.io/api";
        private const string EXCHANGE_NAME = "CEXIO";
        public override string Name => EXCHANGE_NAME;
        public override List<Address> Addresses { get; }

        private static List<string> SupportedProductIds { get; } = new List<string> {"BTC"};
        private string Key { get; }
        private string Secret { get; }

        private CEXIO(string aKey, string aSecret) {
            Key = aKey;
            Secret = aSecret;
        }

        public override async Task<decimal> GetCurrentBalance(string aCurrency) {
            var currency = aCurrency;
            var account = await GetAccountForCurrencyType(currency);
            return 0;
        }

        public override Task<decimal> GetSymbolPrice(string aSymbol, int anInterval) => throw new NotImplementedException();

        public override Task<bool> Convert(string aFromCurrency, string aToCurrency, decimal anAmount, Guid anActionId, bool isBuy, bool isTestMode, int aPrecision, int retryAttempt = 0) => throw new NotImplementedException();

        public override Task<Transfer> Transfer(Transfer aTransfer, Exchange anExchange) => throw new NotImplementedException();

        public static CEXIO AuthenticateNew() {
            var auth = SqlHelper.Select<CEXIOAuth>().FirstOrDefault();
            if (auth != null) return new CEXIO(auth.Key, auth.Secret);
            var newAuth = new CEXIOAuth();
            Console.WriteLine("Enter CEXIO Key");
            newAuth.Key = Console.ReadLine();
            Console.WriteLine("Enter CEXIO Secret");
            newAuth.Secret = Console.ReadLine();
            SqlHelper.Insert(newAuth);
            return new CEXIO(newAuth.Key, newAuth.Secret);
        }

        public override async Task<List<Coin>> GetCoins() {
            var coins = new List<Coin>();
            try {
                foreach (var supportedProduct in SupportedProductIds) {
                    var coin = new Coin {
                        DisplayName = supportedProduct,
                        Name = supportedProduct,
                        Exchange = EXCHANGE_NAME,
                        Tradable = true
                    };
                    var lastPrice = await GetLastPrice(supportedProduct);
                    coin.Price = lastPrice.lprice.ToDecimal();
                    coins.Add(coin);
                }
            } catch {
                Console.WriteLine("Failed to get price for " + EXCHANGE_NAME);
            }
            return coins;
        }

        public override string GetDepositAddress(string aCurrencyType) => throw new NotImplementedException();

        private string BuildLastPriceUrl(string aProductId) => $"{BASE_URL}/{Endpoints.LAST_PRICE}/{aProductId}/{Endpoints.USD}";

        private string BuildAccountBalanceUrl() => $"{BASE_URL}/{Endpoints.ACCOUNT_STATUS}";

        private Task<LastPrice> GetLastPrice(string aProductId) {
            var lastPriceRequest = Request.CreateRequestWithAgent(BuildLastPriceUrl(aProductId), RequestMethods.GET);
            return Request.Get<LastPrice>(lastPriceRequest);
        }

        private Task<Accounts> GetAccountForCurrencyType(string aCurrencyType) {
            var accountRequest = Request.CreateRequestWithAgent(BuildAccountBalanceUrl(), RequestMethods.POST);
            AddAuthHeaders(accountRequest, Endpoints.ACCOUNT_STATUS);
            return Request.Get<Accounts>(accountRequest);
        }

        private static string GenerateSignature(string aTimestamp, string aUrl, string aBody, string aSecret = "") =>
            StringUtil.GetHmacInHex(aSecret, aUrl + aTimestamp + aBody);

        private void AddAuthHeaders(WebRequest aRequest, string aPartialUrl, string aBody = "") {
            var time = DateTimeOffset.Now.ToUnixTimeSeconds().ToString();
            Console.WriteLine(time);
            var test = GenerateSignature(time, aPartialUrl, aBody, Secret);
            Console.WriteLine(test);
            Request.AddHeader(aRequest, HeaderNames.X_AGGR_KEY, Key);
            Request.AddHeader(aRequest, HeaderNames.X_AGGR_TIMESTAMP, time);
            Request.AddHeader(aRequest, HeaderNames.X_AGGR_SIGNATURE, GenerateSignature(time, aPartialUrl, aBody, Secret));
        }

        private static class HeaderNames {
            public const string X_AGGR_KEY = "X-AGGR-KEY";
            public const string X_AGGR_SIGNATURE = "X-AGGR-SIGNATURE";
            public const string X_AGGR_TIMESTAMP = "X-AGGR-TIMESTAMP";
        }

        private static class Endpoints {
            public const string ACCOUNT_STATUS = "get_my_account_status";
            public const string LAST_PRICE = "last_price";
            public const string USD = "USD";
        }
    }
}