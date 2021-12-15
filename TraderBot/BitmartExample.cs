using System.Threading.Tasks;
using System.Net;
using System;
using System.Text.Json;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Security.Cryptography;
using Newtonsoft.Json;

namespace Bitmart {
    public class BitmartExample {
        private const string KEY = "***REMOVED***";
        private const string SECRET = "***REMOVED***";
        private const string MEMO = "bot";
        private const string BASE_URL = "https://api-cloud.bitmart.com";
        private static readonly string UserAgent =
            $"{AssemblyVersionInformation.AssemblyProduct}/{AssemblyVersionInformation.AssemblyVersion} ({AssemblyVersionInformation.AssemblyTitle}; {AssemblyVersionInformation.AssemblyDescription})";

        public async Task Process() {
            while (true) {
                Process("BTC_USD");
                System.Threading.Thread.Sleep(10000);
            }
        }

        private async void Process(string aSymbol) {
            await CancelOrder("AKITA_USDT", 123);
        }
        public async Task<decimal> GetCurrentBalance(string aCurrency) {
            var accountBalanceRequest = CreateRequestWithAgent(BuildAccountBalanceUrl(), "GET");
            await AddAuthHeaders(accountBalanceRequest, accountBalanceRequest.RequestUri.AbsolutePath);
            var response = await Get<Account>(accountBalanceRequest);
            var wallet = response.data.wallet.Find(eachWallet => eachWallet.currency == aCurrency);
            return ToDecimal(wallet?.available);
        }

        public async Task<bool> CancelOrder(string aSymbol, int anOrderId) {
            try {
                var cancelOrderRequest = new CancelOrderRequest() {
                    symbol = aSymbol,
                    order_id = anOrderId
                };
                var request = CreateRequest(BuildCancelOrderUrl(), "POST");
                Console.Write(ToJsonString(cancelOrderRequest));
                await AddAuthHeaders(request, ToJsonString(cancelOrderRequest));
                var response = await Post<CancelOrderResponse>(request, ToJsonString(cancelOrderRequest));
                if (response == null || !SuccessfulServerResponse(response.message)) return false;
                return true;
            }
            catch (Exception anException) {
                Console.WriteLine(anException.Message);
                return false;
            }
        }

        private static decimal ToDecimal(string aString) => decimal.TryParse(aString, out _) ? decimal.Parse(aString) : 0;
        private static bool SuccessfulServerResponse(string aResponse) => aResponse == ServerResponses.OK;

        private static WebRequest CreateRequestWithAgent(string aUrl, string aRequestMethod) {
            var request = CreateRequest(aUrl, aRequestMethod);
            request.Headers["User-Agent"] = UserAgent;
            request.Headers["Content-Length"] = "0";
            return request;
        }

        private static WebRequest CreateRequest(string aUrl, string aRequestMethod) {
            var request = WebRequest.Create(aUrl) as HttpWebRequest;
            System.Diagnostics.Debug.Assert(request != null, nameof(request) + " != null");
            request.Method = aRequestMethod;
            request.Headers["Content-Type"] = "application/json";
            return request;
        }

        private string BuildAccountBalanceUrl() => $"{BASE_URL}/{Endpoints.ACCOUNT}/{Endpoints.V1}/{Endpoints.WALLET}?{ParameterNames.ACCOUNT_TYPE}={AccountTypes.SPOT}";
        private string BuildTimeUrl() => $"{BASE_URL}/{Endpoints.SYSTEM}/{Endpoints.TIME}";
        private string BuildCancelOrderUrl() => $"{BASE_URL}/{Endpoints.SPOT}/{Endpoints.V1}/{Endpoints.CANCELORDER}";

        private async Task AddAuthHeaders(WebRequest aRequest, string aBody = "") {
            var time = await GetTime();
            var sign = GenerateSignature(time, aBody);
            AddHeader(aRequest, HeaderNames.X_BM_KEY, KEY);
            AddHeader(aRequest, HeaderNames.X_BM_TIMESTAMP, time);
            AddHeader(aRequest, HeaderNames.X_BM_SIGN, sign);
            Console.WriteLine(time + System.Environment.NewLine + sign);
        }

        private async Task<string> GetTime() {
            var timeRequest = CreateRequestWithAgent(BuildTimeUrl(), "GET");
            var respone = await Get<Time>(timeRequest);
            return respone.data.server_time.ToString();
        }

        private string GenerateSignature(string aTimestamp, string aBody) =>
            CreateSignature(SECRET, $"{aTimestamp}#{MEMO}#{aBody}");

        private static string CreateSignature(string aSecret, string aQueryString) {
            var keyBytes = Encoding.UTF8.GetBytes(aSecret);
            var queryStringBytes = Encoding.UTF8.GetBytes(aQueryString);
            var hmacsha256 = new HMACSHA256(keyBytes);
            var bytes = hmacsha256.ComputeHash(queryStringBytes);
            return BitConverter.ToString(bytes).Replace("-", "").ToLower();
        }
        private static void AddHeader(WebRequest aRequest, string aHeaderName, string aHeaderValue) => aRequest.Headers[aHeaderName] = aHeaderValue;

        public static async Task<T> Get<T>(WebRequest aRequest) {
            try {
                string respbody;
                await using (var resp = (await aRequest.GetResponseAsync()).GetResponseStream()) {
                    var respR = new StreamReader(resp ?? throw new InvalidOperationException());
                    respbody = await respR.ReadToEndAsync();
                }
                return System.Text.Json.JsonSerializer.Deserialize<T>(respbody);
            }
            catch (Exception ex) {
                Console.WriteLine(ex.Message);
                Console.Write($"Web request exception occurred in ${typeof(T)} exchange");
            }
            return default;
        }

        public static async Task<T> Post<T>(WebRequest aRequest, string aBody) {
            try {
                await using (var streamWriter = new StreamWriter(await aRequest.GetRequestStreamAsync())) {
                    await streamWriter.WriteAsync(aBody);
                }

                var httpResponse = (HttpWebResponse)await aRequest.GetResponseAsync();
                using (var streamReader = new StreamReader(httpResponse.GetResponseStream() ?? throw new InvalidOperationException())) {
                    var result = await streamReader.ReadToEndAsync();
                    return System.Text.Json.JsonSerializer.Deserialize<T>(result);
                }
            }
            catch (Exception ex) {
                Console.WriteLine(ex.Message);
                Console.Write($"Web request exception occurred in ${typeof(T)} exchange");
                throw;
            }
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

        private static class AccountTypes {
            public const string SPOT = "1";
            public const string CONTRACT = "2";
        }

        private static class HeaderNames {
            public const string X_BM_KEY = "X-BM-KEY";
            public const string X_BM_SIGN = "X-BM-SIGN";
            public const string X_BM_TIMESTAMP = "X-BM-TIMESTAMP";
        }

        private class Account {
            public string message { get; set; }
            public int code { get; set; }
            public string trace { get; set; }
            public Data data { get; set; }
        }

        private class Data {
            public string currency { get; set; }
            public string chain { get; set; }
            public string address { get; set; }
            public string address_memo { get; set; }
            public List<Wallet> wallet { get; set; }
        }

        private class Wallet {
            public string currency { get; set; }
            public string name { get; set; }
            public string available { get; set; }
            public string frozen { get; set; }
        }

        private class Time {
            public string message { get; set; }
            public int code { get; set; }
            public string trace { get; set; }
            public TimeData data { get; set; }
        }

        private class TimeData {
            public List<Ticker> tickers { get; set; }
            public long server_time { get; set; }
        }

        private class Ticker {
            public string symbol { get; set; }
            public string last_price { get; set; }
            public string quote_volume_24h { get; set; }
            public string base_volume_24h { get; set; }
            public string high_24h { get; set; }
            public string low_24h { get; set; }
            public string open_24h { get; set; }
            public string close_24h { get; set; }
            public string best_ask { get; set; }
            public string best_ask_size { get; set; }
            public string best_bid { get; set; }
            public string best_bid_size { get; set; }
            public string fluctuation { get; set; }
            public string url { get; set; }
        }

        public class CancelOrderRequest {
            public string symbol { get; set; }
            public int order_id { get; set; }
        }

        public class CancelOrderResponse {
            public int code { get; set; }
            public string trace { get; set; }
            public string message { get; set; }
            public CancelOrderData data { get; set; }
        }

        public class CancelOrderData {
            public bool result { get; set; }
        }

        public static string ToJsonString(object anObj) => JsonConvert.SerializeObject(anObj, new JsonSerializerSettings {
            NullValueHandling = NullValueHandling.Ignore
        });

        private static class ServerResponses {
            public static readonly string OK = "OK";
        }
    }
}