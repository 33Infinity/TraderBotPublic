using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using Trader.Models;
using Trader.Models.Bitmart;
using Trader.Models.Bitmart.Account;
using Trader.Models.Bitmart.Public;
using Trader.Models.Bitmart.SpotTrading.Order;
using Trader.Network.Requests;
using Trader.Storage;
using Trader.Utils;
using Request = Trader.Network.Requests.Request;

namespace Trader.Exchanges {
    public class Bitmart : Exchange {
        private const string BASE_URL = "https://api-cloud.bitmart.com";
        private const string EXCHANGE_NAME = "Bitmart";
        private static List<string> SupportedProductIds { get; } = new List<string> {"BTC_USDC"};
        public override List<Address> Addresses { get; }
        private string Key { get; }
        private string Secret { get; }
        private string Memo { get; }

        public override string Name => EXCHANGE_NAME;

        private Bitmart(string aKey, string aSecret, string aMemo, List<Address> someAddresses) {
            Key = aKey;
            Secret = aSecret;
            Memo = aMemo;
            Addresses = someAddresses;
        }

        public static Bitmart AuthenticateNew() {
            var auth = SqlHelper.Select<BitmartAuth>().FirstOrDefault();
            if (auth != null) return new Bitmart(auth.Key, auth.Secret, auth.Memo, PopulateAddresses(auth));
            var newAuth = new BitmartAuth();
            Console.WriteLine("Enter Bitmart Key");
            newAuth.Key = Console.ReadLine();
            Console.WriteLine("Enter Bitmart Secret");
            newAuth.Secret = Console.ReadLine();
            Console.WriteLine("Enter Bitmart Memo");
            newAuth.Memo = Console.ReadLine();
            Console.WriteLine("Enter Coinbase Pro USDC Address");
            newAuth.USDCAddress = Console.ReadLine();
            Console.WriteLine("Enter Coinbase Pro BTC Address");
            newAuth.BTCAddress = Console.ReadLine();
            SqlHelper.Insert(newAuth);
            return new Bitmart(newAuth.Key, newAuth.Secret, newAuth.Memo, PopulateAddresses(newAuth));
        }

        private static List<Address> PopulateAddresses(BitmartAuth anAuthModel) => new List<Address> {Address.New("USDC", anAuthModel.USDCAddress), Address.New("BTC", anAuthModel.BTCAddress)};

        public override List<Coin> GetCoins() {
            var coins = new List<Coin>();
            foreach (var supportedProduct in SupportedProductIds) {
                var coin = new Coin {
                    DisplayName = supportedProduct,
                    Name = supportedProduct,
                    Exchange = EXCHANGE_NAME,
                    Tradable = true
                };
                var ticker = GetTicker(supportedProduct);
                coin.Price = ticker.data.tickers.First().last_price.ToDecimal();
                coins.Add(coin);
            }
            return coins;
        }

        private string GetTime() {
            var timeRequest = Request.CreateRequest(BuildTimeUrl(), RequestMethods.GET);
            var respone = Request.Get<Time>(timeRequest);
            return respone.data.server_time.ToString();
        }

        private string GenerateSignature(string aTimestamp, string aBody) =>
            CreateSignature(Secret, $"{aTimestamp}#{Memo}#{aBody}");

        private static string CreateSignature(string aSecret, string aQueryString) {
            var keyBytes = Encoding.UTF8.GetBytes(aSecret);
            var queryStringBytes = Encoding.UTF8.GetBytes(aQueryString);
            var hmacsha256 = new HMACSHA256(keyBytes);

            var bytes = hmacsha256.ComputeHash(queryStringBytes);

            return BitConverter.ToString(bytes).Replace("-", "").ToLower();
        }

        private string BuildAccountBalanceUrl() => $"{BASE_URL}/{Endpoints.ACCOUNT}/{Endpoints.V1}/{Endpoints.WALLET}?{ParameterNames.ACCOUNT_TYPE}={AccountTypes.SPOT}";

        private string BuildTickerUrl(string aProductId) => $"{BASE_URL}/{Endpoints.SPOT}/{Endpoints.V1}/{Endpoints.TICKER}?{ParameterNames.SYMBOL}={aProductId}";

        private string BuildOrderUrl() => $"{BASE_URL}/{Endpoints.SPOT}/{Endpoints.V1}/{Endpoints.SUBMITORDER}";

        private string BuildWithdrawalUrl() => $"{BASE_URL}/{Endpoints.ACCOUNT}/{Endpoints.V1}/{Endpoints.WITHDRAWAL}/{Endpoints.APPLY}";

        private string BuildTimeUrl() => $"{BASE_URL}/{Endpoints.SYSTEM}/{Endpoints.TIME}";

        private Currency GetTicker(string aProductId) {
            var tickerRequest = Request.CreateRequest(BuildTickerUrl(aProductId), RequestMethods.GET);
            return Request.Get<Currency>(tickerRequest);
        }

        public override decimal GetCurrentBalance(string aCurrency) {
            var accountBalanceRequest = Request.CreateRequest(BuildAccountBalanceUrl(), RequestMethods.GET);
            AddAuthHeaders(accountBalanceRequest, accountBalanceRequest.RequestUri.AbsolutePath);
            var response = Request.Get<Account>(accountBalanceRequest);
            var wallet = response.data.wallet.Find(eachWallet => eachWallet.currency == aCurrency);
            return wallet?.available.ToDecimal() ?? 0;
        }

        public override bool Convert(string aFromCurrency, string aToCurrency, decimal anAmount) {
            try {
                var orderRequest = new Models.Bitmart.SpotTrading.Order.Request {
                    symbol = CurrenciesToSymbol(aFromCurrency, aToCurrency),
                    side = PurchaseTypes.SELL,
                    type = OrderTypes.MARKET,
                    size = anAmount.ToString()
                };
                var request = Request.CreateRequest(BuildOrderUrl(), RequestMethods.POST);
                AddAuthHeaders(request, orderRequest.ToJsonString());
                var response = Request.Post<Response>(request, orderRequest.ToJsonString());
                if (response == null || !SuccessfulServerResponse(response.message)) return false;
                StoreConversion(response.data.order_id.ToString(), aFromCurrency, aToCurrency, anAmount);
                return true;
            } catch (Exception anexception) {
                Console.WriteLine(anexception.Message);
                return false;
            }
        }

        public override Transfer Transfer(Transfer aTransfer, Exchange anExchange) {
            try {
                var withdrawalRequest = new Models.Bitmart.SpotTrading.Withdrawal.Request {
                    currency = aTransfer.CurrencyType,
                    amount = aTransfer.StartingAmount.ToString(),
                    destination = aTransfer.ToExchange,
                    address = anExchange.GetDepositAddress(aTransfer.CurrencyType),
                    address_memo = TransferMemo(aTransfer.CurrencyType, anExchange.Name, aTransfer.StartingAmount.ToString())
                };
                var test = $"?currency={aTransfer.CurrencyType}&amount={aTransfer.StartingAmount}&destination={aTransfer.ToExchange}&address={anExchange.GetDepositAddress(aTransfer.CurrencyType)}";
                var request = Request.CreateRequest(BuildWithdrawalUrl() + test, RequestMethods.POST);
                //AddAuthHeaders(request, request.RequestUri.AbsolutePath + test);
                AddAuthHeaders(request, withdrawalRequest.ToJsonString());
                var response = Request.Post<Models.Bitmart.SpotTrading.Withdrawal.Response>(request, withdrawalRequest.ToJsonString());
                return StoreTransfer(aTransfer, response.data.withdraw_id, aTransfer.StartingAmount, "");
            } catch (Exception exception) {
                Console.WriteLine(exception.Message);
                return null;
            }
        }

        private void AddAuthHeaders(WebRequest aRequest, string aBody = "") {
            var time = GetTime();
            var sig = GenerateSignature(time, aBody);
            Console.WriteLine(time);
            Console.WriteLine(sig);
            Request.AddHeader(aRequest, HeaderNames.X_BM_KEY, Key);
            Request.AddHeader(aRequest, HeaderNames.X_BM_TIMESTAMP, time);
            //Request.AddHeader(aRequest, HeaderNames.X_BM_SIGN, GenerateSignature(time, aBody));
            Request.AddHeader(aRequest, HeaderNames.X_BM_SIGN, GenerateSignature(time, aBody));
        }

        private static string CurrenciesToSymbol(string aFromCurrency, string aToCurrency) => $"{aFromCurrency}_{aToCurrency}";

        private static bool SuccessfulServerResponse(string aResponse) => aResponse == ServerResponses.OK;

        private static string TransferMemo(string aCurrency, string aToExchange, string anAmount) => $"Sending {aCurrency} from {EXCHANGE_NAME}";

        private static class HeaderNames {
            public const string X_BM_KEY = "X-BM-KEY";
            public const string X_BM_SIGN = "X-BM-SIGN";
            public const string X_BM_TIMESTAMP = "X-BM-TIMESTAMP";
        }

        private static class Endpoints {
            public const string ACCOUNT = "account";
            public const string APPLY = "apply";
            public const string DEPOSIT = "deposit";
            public const string SPOT = "spot";
            public const string SUBMITORDER = "submit_order";
            public const string SYSTEM = "system";
            public const string TICKER = "ticker";
            public const string TIME = "time";
            public const string V1 = "v1";
            public const string WALLET = "wallet";
            public const string WITHDRAWAL = "withdraw";
        }

        private static class ParameterNames {
            public const string ACCOUNT_TYPE = "account_type";
            public const string CURENCY = "currency";
            public const string SYMBOL = "symbol";
        }

        private static class OrderTypes {
            public const string LIMIT = "limit";
            public const string MARKET = "market";
        }

        private static class PurchaseTypes {
            public const string BUY = "buy";
            public const string SELL = "sell";
        }

        private static class AccountTypes {
            public const string SPOT = "1";
            public const string CONTRACT = "2";
        }

        private static class ServerResponses {
            public static readonly string OK = "OK";
        }
    }
}