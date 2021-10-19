using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Trader.Models;
using Trader.Models.CoinbasePro;
using Trader.Models.CoinbasePro.Account;
using Trader.Models.CoinbasePro.Conversion;
using Trader.Models.CoinbasePro.Public;
using Trader.Models.CoinbasePro.Withdrawal;
using Trader.Network.Requests;
using Trader.Storage;
using Trader.Utils;
using Request = Trader.Models.CoinbasePro.Conversion.Request;

namespace Trader.Exchanges {
    public sealed class CoinbasePro : CoinbaseParent {
        private const string BASE_URL = "https://api.pro.coinbase.com";
        private const string PRODUCT_CACHE_KEY = "PRODUCT_CACHE_KEY";
        private const string EXCHANGE_NAME = "CoinbasePro";
        private const string BASE_STORED_CURRENCY = "USDC";
        public override string Name => EXCHANGE_NAME;
        private string Passphrase { get; }
        public override List<Address> Addresses { get; }
        private static string BuildProductUrl => $"{BASE_URL}/{Endpoints.PRODUCTS}";

        private CoinbasePro(string aKey, string aSecret, string aPassphrase, List<Address> someAddresses) {
            Key = aKey;
            Secret = aSecret;
            Passphrase = aPassphrase;
            Addresses = someAddresses;
        }

        public override async Task<decimal> GetCurrentBalance(string aCurrency) {
            var account = await GetAccountFromCurrency(BASE_STORED_CURRENCY);
            return account?.balance.ToDecimal() ?? 0;
        }

        private async Task<Account> GetAccountFromCurrency(string aCurrency) {
            var accounts = await GetAccounts();
            return accounts.Find(eachAccount => eachAccount.currency == aCurrency);
        }

        public override async Task<bool> Convert(string aFromCurrency, string aToCurrency, decimal anAmount, Guid anActionId, bool isBuy, bool isTestMode, int aPrecision, int retryAttempt = 0) {
            try {
                var conversionRequest = new Request {
                    from = aFromCurrency,
                    to = aToCurrency,
                    amount = anAmount.ToTwoDecimalString()
                };
                var request = Network.Requests.Request.CreateRequestWithAgent(BuildConversionUrl(), RequestMethods.POST);
                AddAuthHeaders(request, request.RequestUri.AbsolutePath);
                var response = await Network.Requests.Request.Post<Response>(request, conversionRequest.ToJsonString());
                if (string.IsNullOrEmpty(response.id)) return false;
                StoreConversion(int.Parse(response.id), aFromCurrency, aToCurrency, anAmount, anActionId, conversionRequest.ToJsonString(), response.ToJsonString());
                return true;
            } catch (Exception anexception) {
                Console.WriteLine(anexception.Message);
                return false;
            }
        }

        public override async Task<Transfer> Transfer(Transfer aTransfer, Exchange anExchange) {
            try {
                var addressToSendTo = anExchange.GetDepositAddress(aTransfer.CurrencyType);
                var withdrawalRequest = Network.Requests.Request.CreateRequestWithAgent(BuildWithdrawalUrl(), RequestMethods.POST);
                var cryptoRequest = new CryptoRequest {
                    amount = aTransfer.StartingAmount.ToDouble(),
                    currency = aTransfer.CurrencyType,
                    crypto_address = addressToSendTo,
                    no_destination_tag = true
                };
                AddAuthHeaders(withdrawalRequest, withdrawalRequest.RequestUri.AbsolutePath, cryptoRequest.ToJsonString());
                var cryptoResponse = await Network.Requests.Request.Post<CryptoResponse>(withdrawalRequest, cryptoRequest.ToJsonString());
                return StoreTransfer(aTransfer, cryptoResponse.id, cryptoResponse.amount.ToDecimal(), cryptoResponse.fee);
            } catch (Exception exception) {
                Console.Write($"Transfer failed from {EXCHANGE_NAME} to {aTransfer.ToExchange} due to following exception {exception.Message}");
                return null;
            }
        }

        public static CoinbasePro AuthenticateNew() {
            var auth = SqlHelper.Select<CoinbaseProAuth>().FirstOrDefault();
            if (auth != null) return new CoinbasePro(auth.Key, auth.Secret, auth.Passprase, PopulateAddresses(auth));
            var newAuth = new CoinbaseProAuth();
            Console.WriteLine("Enter Coinbase Pro Key");
            newAuth.Key = Console.ReadLine();
            Console.WriteLine("Enter Coinbase Pro Secret");
            newAuth.Secret = Console.ReadLine();
            Console.WriteLine("Enter Coinbase Pro Passphrase");
            newAuth.Passprase = Console.ReadLine();
            Console.WriteLine("Enter Coinbase Pro USDC Address");
            newAuth.USDCAddress = Console.ReadLine();
            Console.WriteLine("Enter Coinbase Pro BTC Address");
            newAuth.BTCAddress = Console.ReadLine();
            SqlHelper.Insert(newAuth);
            return new CoinbasePro(newAuth.Key, newAuth.Secret, newAuth.Passprase, PopulateAddresses(newAuth));
        }

        private static List<Address> PopulateAddresses(CoinbaseProAuth anAuthModel) => new List<Address> {Address.New("USDC", anAuthModel.USDCAddress), Address.New("BTC", anAuthModel.BTCAddress)};

        public override async Task<List<Coin>> GetCoins() {
            var coins = new List<Coin>();
            var productRequest = Network.Requests.Request.CreateRequestWithAgent(BuildProductUrl, RequestMethods.GET);
            var products = await Cache.GetIfAbsentSet(PRODUCT_CACHE_KEY, () => Network.Requests.Request.Get<List<Product>>(productRequest), DateTime.Now.AddHours(1));
            foreach (var product in products) {
                if (!SupportedProductIds.Contains(product.id)) continue;
                var coin = new Coin {
                    Exchange = EXCHANGE_NAME,
                    Name = product.base_currency,
                    DisplayName = product.display_name,
                    Tradable = !product.trading_disabled
                };
                var productTicker = await GetProductTicker(product.id);
                coin.Price = productTicker.price.ToDecimal();
                coins.Add(coin);
            }
            return coins;
        }

        private string BuildAccountsUrl() => $"{BASE_URL}/{Endpoints.ACCOUNTS}";

        private string BuildConversionUrl() => $"{BASE_URL}/{Endpoints.CONVERSIONS}";

        private string BuildProductTickerUrl(string aProductId) => $"{BASE_URL}/{Endpoints.PRODUCTS}/{aProductId}/{Endpoints.PRODUCT_TICKER}";

        private string BuildWithdrawalUrl() => $"{BASE_URL}/{Endpoints.WITHDRAWALS}/{Endpoints.CRYPTO}";

        private Task<Ticker> GetProductTicker(string aProductId) {
            var productTickerRequest = Network.Requests.Request.CreateRequestWithAgent(BuildProductTickerUrl(aProductId), RequestMethods.GET);
            return Network.Requests.Request.Get<Ticker>(productTickerRequest);
        }

        private Task<List<Account>> GetAccounts() {
            var accountRequest = Network.Requests.Request.CreateRequestWithAgent(BuildAccountsUrl(), RequestMethods.GET);
            AddAuthHeaders(accountRequest, accountRequest.RequestUri.AbsolutePath);
            return Network.Requests.Request.Get<List<Account>>(accountRequest);
        }

        private void AddAuthHeaders(WebRequest aRequest, string aPartialUrl, string aBody = "") {
            var time = (double) DateTimeOffset.Now.ToUnixTimeSeconds();
            Network.Requests.Request.AddHeader(aRequest, HeaderNames.CB_ACCESS_KEY, Key);
            Network.Requests.Request.AddHeader(aRequest, HeaderNames.CB_ACCESS_PASSPHRASE, Passphrase);
            Network.Requests.Request.AddHeader(aRequest, HeaderNames.CB_ACCESS_TIMESTAMP, time.ToString());
            Network.Requests.Request.AddHeader(aRequest, HeaderNames.CB_ACCESS_SIGN, ComputeSignature(aRequest.Method, Secret, time, aPartialUrl, aBody));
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
            public const string CONVERSIONS = "conversions";
            public const string CRYPTO = "crypto";
            public const string PRODUCTS = "products";
            public const string PRODUCT_TICKER = "ticker";
            public const string WITHDRAWALS = "withdrawals";
        }
    }
}