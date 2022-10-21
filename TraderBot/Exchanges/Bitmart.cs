using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Trader.Models;
using Trader.Models.Bitmart;
using Trader.Models.Bitmart.Account;
using Trader.Models.Bitmart.Public;
using Trader.Models.Bitmart.SpotTrading.Order;
using Trader.Network.Requests;
using Trader.Storage;
using Trader.Utils;
using Request = Trader.Network.Requests.Request;
using BusinessObjects;

namespace Trader.Exchanges {
    public class Bitmart : Exchange {
        private const string BASE_URL = "https://api-cloud.bitmart.com";
        private const string EXCHANGE_NAME = "Bitmart";
        private static List<string> SupportedProductIds { get; } = new List<string> {"BTC_USDC", "LTC_BTC", "LTC_ETH", "ETH_BTC", "XLM_BTC", "XLM_ETH"};
        public override List<Address> Addresses { get; }
        private string Key { get; }
        private string Secret { get; }
        private string Memo { get; }

        public override string Name => EXCHANGE_NAME;

        private Bitmart(string aKey, string aSecret, string aMemo) {
            Key = aKey;
            Secret = aSecret;
            Memo = aMemo;
        }

        public static Bitmart AuthenticateNew(string aUsername, string aSymbol) {
            var auth = AuthBO.GetByExchangeUsername(EXCHANGE_NAME, aUsername);
            if (auth != null) return new Bitmart(auth.ApiKey, auth.ApiSecret, auth.Memo);
            Console.WriteLine("Enter Bitmart Key");
            var key = Console.ReadLine();
            Console.WriteLine("Enter Bitmart Secret");
            var secret = Console.ReadLine();
            Console.WriteLine("Enter Bitmart Memo");
            var memo = Console.ReadLine();
            auth = AuthBO.New(EXCHANGE_NAME, aUsername, key, secret, memo, aSymbol, "", "");
            auth.Save();
            return new Bitmart(key, secret, memo);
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
                    var ticker = await GetTicker(supportedProduct);
                    coin.Price = ticker.data.tickers.First().last_price.ToDecimal();
                    coin.Bid = ticker.data.tickers.First().best_bid.ToDecimal();
                    coin.Ask = ticker.data.tickers.First().best_ask.ToDecimal();
                    coins.Add(coin);
                }
            } catch {
                Console.WriteLine("Failed to get price for " + EXCHANGE_NAME);
            }
            return coins;
        }

        public async override Task<string> GetTime() {
            var timeRequest = Request.CreateRequestWithAgent(BuildTimeUrl(), RequestMethods.GET);
            var response = await Request.Get<Time>(timeRequest);
            return response.data.server_time.ToString();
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
        private string BuildCancelOrderUrl() => $"{BASE_URL}/{Endpoints.SPOT}/{Endpoints.V1}/{Endpoints.SUBMITORDER}";

        private string BuildOrderDetailUrl(long anOrderId, string aFromCurrency, string aToCurrency)
            => $"{BASE_URL}/{Endpoints.SPOT}/{Endpoints.V1}/{Endpoints.ORDERDETAIL}?{ParameterNames.ORDER_ID}={anOrderId}&{ParameterNames.SYMBOL}={FormatSymbol(aFromCurrency, aToCurrency)}";

        private string BuildWithdrawalUrl() => $"{BASE_URL}/{Endpoints.ACCOUNT}/{Endpoints.V1}/{Endpoints.WITHDRAWAL}/{Endpoints.APPLY}";

        private string BuildTimeUrl() => $"{BASE_URL}/{Endpoints.SYSTEM}/{Endpoints.TIME}";

        private async Task<Currency> GetTicker(string aProductId) {
            var tickerRequest = Request.CreateRequestWithAgent(BuildTickerUrl(aProductId), RequestMethods.GET);
            var currency = await Request.Get<Currency>(tickerRequest);
            return currency;
        }

        public override async Task<decimal> GetCurrentBalance(string aCurrency) {
            var accountBalanceRequest = Request.CreateRequestWithAgent(BuildAccountBalanceUrl(), RequestMethods.GET);
            await AddAuthHeaders(accountBalanceRequest, accountBalanceRequest.RequestUri.AbsolutePath);
            var response = await Request.Get<Account>(accountBalanceRequest);
            var wallet = response.data.wallet.Find(eachWallet => eachWallet.currency == aCurrency);
            return wallet?.available.ToDecimal() ?? 0;
        }

        public override Task<decimal> GetSymbolPrice(string aSymbol, int anInterval) => throw new NotImplementedException();

        public override async Task<bool> Convert(string aFromCurrency, string aToCurrency, decimal anAmount, Guid anActionId, bool isBuy, bool isTestMode, int aPrecision, int retryAttempt = 0) {
            try {
                var orderRequest = new Models.Bitmart.SpotTrading.Order.Request {
                    symbol = CurrenciesToSymbol(aFromCurrency, aToCurrency),
                    side = isBuy ? PurchaseTypes.BUY : PurchaseTypes.SELL,
                    type = isBuy ? OrderTypes.MARKET : OrderTypes.LIMIT
                };
                if (orderRequest.side == PurchaseTypes.BUY) {
                    orderRequest.notional = anAmount.ToFourDecimalString();
                } else {
                    orderRequest.size = anAmount.ToString();
                    orderRequest.price = "0.001";
                }
                var request = Request.CreateRequest(BuildOrderUrl(), RequestMethods.POST);
                await AddAuthHeaders(request, orderRequest.ToJsonString());
                var response = await Request.Post<Response>(request, orderRequest.ToJsonString());
                if (response == null || !SuccessfulServerResponse(response.message)) return false;
                StoreConversion(response.data.order_id, aFromCurrency, aToCurrency, anAmount, anActionId, orderRequest.ToJsonString(), response.ToString());
                await PrintOrderDetail(response.data.order_id, aFromCurrency, aToCurrency);
                return true;
            } catch (Exception anexception) {
                Console.WriteLine(anexception.Message);
                return false;
            }
        }

        public override async Task<bool> CancelOrder(string aSymbol, int anOrderId) {
            try {
                var cancelOrderRequest = new CancelOrderRequest() {
                    symbol = aSymbol,
                    order_id = anOrderId
                };
                var request = Request.CreateRequest(BuildCancelOrderUrl(), RequestMethods.POST);
                await AddAuthHeaders(request, cancelOrderRequest.ToJsonString());
                var response = await Request.Post<CancelOrderResponse>(request, cancelOrderRequest.ToJsonString());
                if (response == null || !SuccessfulServerResponse(response.message)) return false;
                return true;
            }
            catch (Exception anException) {
                Console.WriteLine(anException.Message);
                return false;
            }
        }

        private async Task PrintOrderDetail(long anOrderId, string aFromCurrency, string aToCurrency) {
            var detailRequest = Request.CreateRequestWithAgent(BuildOrderDetailUrl(anOrderId, aFromCurrency, aToCurrency), RequestMethods.GET);
            await AddAuthHeaders(detailRequest, detailRequest.RequestUri.AbsolutePath);
            var response = await Request.Get<DetailResponse>(detailRequest);
            Console.WriteLine($"Performed {response.data.side} with currency {aToCurrency} at price of {response.data.filled_notional} with size of {response.data.filled_size}");
        }

        public override async Task<Transfer> Transfer(Transfer aTransfer, Exchange anExchange) {
            try {
                var withdrawalRequest = new Models.Bitmart.SpotTrading.Withdrawal.Request {
                    currency = aTransfer.CurrencyType,
                    amount = aTransfer.StartingAmount.ToTwoDecimalString(),
                    destination = aTransfer.ToExchange,
                    address = anExchange.GetDepositAddress(aTransfer.CurrencyType)
                };
                var request = Request.CreateRequest(BuildWithdrawalUrl(), RequestMethods.POST);
                await AddAuthHeaders(request, withdrawalRequest.ToJsonString());
                var response = await Request.Post<Models.Bitmart.SpotTrading.Withdrawal.Response>(request, withdrawalRequest.ToJsonString());
                return StoreTransfer(aTransfer, response.data.withdraw_id, aTransfer.StartingAmount, "");
            } catch (Exception exception) {
                Console.WriteLine(exception.Message);
                return null;
            }
        }

        private async Task AddAuthHeaders(WebRequest aRequest, string aBody = "") {
            var time = await GetTime();
            Request.AddHeader(aRequest, HeaderNames.X_BM_KEY, Key);
            Request.AddHeader(aRequest, HeaderNames.X_BM_TIMESTAMP, time);
            Request.AddHeader(aRequest, HeaderNames.X_BM_SIGN, GenerateSignature(time, aBody));
        }

        private static string CurrenciesToSymbol(string aFromCurrency, string aToCurrency) {
            var currency1 = aFromCurrency != Globals.STATIC_CURRENCY ? aFromCurrency : aToCurrency;
            var currency2 = aFromCurrency == Globals.STATIC_CURRENCY ? aFromCurrency : aToCurrency;
            return FormatSymbol(currency1, currency2);
        }

        private static string FormatSymbol(string aFromCurrency, string aToCurrency) => $"{aFromCurrency}_{aToCurrency}";

        private static bool SuccessfulServerResponse(string aResponse) => aResponse == ServerResponses.OK;

        private static class HeaderNames {
            public const string X_BM_KEY = "X-BM-KEY";
            public const string X_BM_SIGN = "X-BM-SIGN";
            public const string X_BM_TIMESTAMP = "X-BM-TIMESTAMP";
        }

        private static class Endpoints {
            public const string ACCOUNT = "account";
            public const string APPLY = "apply";
            public const string CANCELORDER = "cancel_order";
            public const string ORDERDETAIL = "order_detail";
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
            public const string ORDER_ID = "order_id";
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