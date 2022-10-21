using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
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
        public override List<Address> Addresses { get; }
        private string BuildTimeUrl => $"{PRO_BASE_URL}/{Endpoints.TIME}";

        private Coinbase(string aKey, string aSecret) {
            Key = aKey;
            Secret = aSecret;
        }

        public override async Task<decimal> GetCurrentBalance(string aCurrency) {
            var currency = aCurrency;
            if (MappedCurrencies.ContainsKey(aCurrency)) currency = MappedCurrencies[aCurrency];
            var account = await GetAccountForCurrencyType(currency);
            return account?.data.balance.amount.ToDecimal() ?? 0;
        }

        public override Task<decimal> GetSymbolPrice(string aSymbol, int anInterval) => throw new NotImplementedException();

        public override Task<bool> Convert(string aFromCurrency, string aToCurrency, decimal anAmount, Guid anActionId, bool isBuy, bool isTestMode, int aPrecision, int retryAttempt = 0) => throw new NotImplementedException();

        public override Task<Transfer> Transfer(Transfer aTransfer, Exchange anExchange) => throw new NotImplementedException();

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

        public override async Task<List<Coin>> GetCoins() {
            var coins = new List<Coin>();
            try {
                foreach (var supportedProduct in SupportedProductIds) {
                    var coin = new Coin();
                    var name = supportedProduct.FirstStringFromSplit('-');
                    coin.DisplayName = name;
                    coin.Name = name;
                    coin.Exchange = EXCHANGE_NAME;
                    coin.Tradable = true;
                    var spotPrice = await GetSpotPrice(supportedProduct);
                    coin.Price = spotPrice.data.amount.ToDecimal();
                    coins.Add(coin);
                }
            } catch {
                Console.WriteLine("Failed to get price for " + EXCHANGE_NAME);
            }
            return coins;
        }

        public override string GetDepositAddress(string aCurrencyType) => throw new NotImplementedException();

        private string BuildSpotPriceUrl(string aProductId) => $"{BASE_URL}/{Endpoints.PRICES}/{aProductId}/{Endpoints.SPOT}";

        private string BuildAccountBalanceUrl(string aCurrencyType) => $"{BASE_URL}/{Endpoints.ACCOUNTS}/{aCurrencyType}";

        private Task<SpotPrice> GetSpotPrice(string aProductId) {
            var spotPriceRequest = Request.CreateRequestWithAgent(BuildSpotPriceUrl(aProductId), RequestMethods.GET);
            return Request.Get<SpotPrice>(spotPriceRequest);
        }

        private async Task<Account> GetAccountForCurrencyType(string aCurrencyType) {
            var accountRequest = Request.CreateRequestWithAgent(BuildAccountBalanceUrl(aCurrencyType), RequestMethods.GET);
            await AddAuthHeaders(accountRequest, $"/v2/{Endpoints.ACCOUNTS}/{aCurrencyType}");
            return await Request.Get<Account>(accountRequest);
        }

        private async Task AddAuthHeaders(WebRequest aRequest, string aPartialUrl, string aBody = "") {
            var time = await GetTime(BuildTimeUrl);
            var epoch =  time.epoch.ToString();
            Request.AddHeader(aRequest, HeaderNames.CB_ACCESS_KEY, Key);
            Request.AddHeader(aRequest, HeaderNames.CB_ACCESS_TIMESTAMP, epoch);
            Request.AddHeader(aRequest, HeaderNames.CB_ACCESS_SIGN, GenerateSignature(epoch, aRequest.Method, aPartialUrl, aBody, Secret));
        }

        private static class Endpoints {
            public const string ACCOUNTS = "accounts";
            public const string PRICES = "prices";
            public const string SPOT = "spot";
            public const string TIME = "time";
        }
    }
}