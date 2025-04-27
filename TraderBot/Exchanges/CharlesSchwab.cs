using BusinessObjects;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;
using System.Web;
using Trader.Models.TDAmeritrade;
using Trader.Network.Requests;
using Utilities;
using Trader.Utils;
using System.Net.Http;
using System.Text;

namespace Trader.Exchanges {
    public class CharlesSchwab : Exchange {
        private class HeaderNames {
            public const string AUTHORIZATION = "Authorization";
        }
        private const string BASE_URL = "https://api.schwabapi.com";
        private const string EXCHANGE_NAME = "CharlesSchwab";
        public override string Name => EXCHANGE_NAME;
        public override bool IsCrypto => false;
        private AuthBO AuthBO { get; }

        public static async Task<CharlesSchwab> AuthenticateNew(string aUsername) {
            var auth = AuthBO.GetByExchangeUsername(EXCHANGE_NAME, aUsername);
            if (auth != null) return new CharlesSchwab(auth);
            return null;
        }

        private CharlesSchwab(AuthBO anAuthBO) {
            AuthBO = anAuthBO;
        }

        public override async Task<CandlestickChartBO> GetCandleStickData(string aSymbol, DateTime? aStartTime, int anIntervalInMinutes, int aPrecision) {
            var candlesticks = await GetCandleSticks(aSymbol, aStartTime, anIntervalInMinutes, aPrecision);
            return CandlestickChartBO.New(aSymbol, candlesticks, aPrecision, anIntervalInMinutes);
        }

        public override async Task<List<CandlestickBO>> GetCandleSticks(string aSymbol, DateTime? aStartTime, int anIntervalInMinutes, int aPrecision) {
            WebRequest request = null;
            try {
                var bos = new List<CandlestickBO>();
                long? epochMilliseconds = aStartTime.HasValue
                    ? new DateTimeOffset(aStartTime.Value).ToUnixTimeMilliseconds()
                    : (long?)null;
                //var endDate = startDate + 25200000 + 1800000;
                //var url = $"{BASE_URL}/marketdata/v1/quotes?symbols={urlEncodedSymbols}";
                var url = $"{BASE_URL}/marketdata/v1/pricehistory?symbol={aSymbol}&period=1&periodType=day&frequencyType=minute&frequency=1&endDate={epochMilliseconds}&needExtendedHoursData=false";
                //request = Request.CreateHeaderLessRequest(url, RequestMethods.GET);
                //Request.AddHeader(request, HeaderNames.AUTHORIZATION, $"Bearer {AuthBO.AccessToken}");
                try {

                    var headers = new Dictionary<string, string>
                    {
                        { "Authorization", $"Bearer {AuthBO.AccessToken}" },
                    };
                    var response = await Request.Get(url, headers);
                    if (response == null) {
                        await RefreshAccessToken();
                        headers = new Dictionary<string, string>
                        {
                            { "Authorization", $"Bearer {AuthBO.AccessToken}" },
                        };
                        response = await Request.Get(url, headers);
                    }
                    var priceHistory = response.DeserializeObjectFromString<PriceHistory>();

                    //var response = await Request.Get<PriceHistory>(request);
                    foreach (var candle in priceHistory.candles) {
                        var utcTime = DateTimeOffset.FromUnixTimeMilliseconds(candle.datetime).UtcDateTime;
                        var localTime = utcTime.ToLocalTime();
                        if (localTime.TimeOfDay > new TimeSpan(13, 30, 0)) {
                            break;
                        }
                        bos.Add(CandlestickBO.New(Name, aSymbol, localTime, localTime.AddMinutes(1), candle.open, candle.close, candle.low, candle.high, candle.volume, 0, 0, 0, 0));
                    }
                }
                catch (Exception ex) {
                    Console.Write(ex.Message);
                }
                return bos;

            }
            catch (Exception ex) {
                return new List<CandlestickBO>();
            }
        }


        public override Task<bool> Convert(string aFromCurrency, string aToCurrency, decimal anAmount, Guid anActionId, bool isBuy, bool isTestMode, int aPrecision, int retryAttempt = 0) {
            return Task.FromResult(true);
        }

        public override async Task<decimal> GetCurrentBalance(string aCurrency) {
            return 20000;
        }

        public static string Base64Encode(string plainText) {
            var plainTextBytes = System.Text.Encoding.UTF8.GetBytes(plainText);
            return System.Convert.ToBase64String(plainTextBytes);
        }

        private async Task RefreshAccessToken() {
            try {
                var httpClient = new HttpClient();
                var content = new StringContent("grant_type=refresh_token&refresh_token=" + AuthBO.RefreshToken, Encoding.UTF8, "application/x-www-form-urlencoded");
                httpClient.DefaultRequestHeaders.Add("Authorization", "Basic " + Base64Encode(AuthBO.ApiKey + ":" + AuthBO.ApiSecret));
                var response = httpClient.PostAsync("https://api.schwabapi.com/v1/oauth/token", content).Result;
                var responseJson = await response.Content.ReadAsStringAsync();
                AuthBO.AccessToken = JObject.Parse(responseJson).SelectToken("access_token").ToString();
            }
            catch (Exception ex) {
                throw;
            }
        }

        public override async Task<List<Models.Stock>> GetSymbolPrices(List<string> someSymbols, DateTime aDateTime) {
            var stocks = new List<Models.Stock>();
            var urlEncodedSymbols = HttpUtility.UrlEncode(string.Join(",", someSymbols));
            var url = $"{BASE_URL}/marketdata/v1/quotes?symbols={urlEncodedSymbols}";
            var headers = new Dictionary<string, string>
            {
                { "Authorization", $"Bearer {AuthBO.AccessToken}" },
            };
            var response = await Request.Get(url, headers);
            if (response == null) {
                await RefreshAccessToken();
                headers = new Dictionary<string, string>
                {
                    { "Authorization", $"Bearer {AuthBO.AccessToken}" },
                };
                response = await Request.Get(url, headers);
            }
            var jObj = JObject.Parse(response);
            var quotes = new Dictionary<string, Dictionary<string, object>>();
            foreach (var property in jObj.Properties()) {
                string symbol = property.Name;
                var symbolData = property.Value as JObject;
                if (symbolData != null && symbolData.TryGetValue("quote", out JToken quoteToken)) {
                    var quoteDetails = quoteToken.ToObject<Dictionary<string, object>>();
                    quotes[symbol] = quoteDetails;
                }
            }
            foreach (var kvp in quotes) {
                var name = kvp.Key;
                var openPrice = kvp.Value["lastPrice"].ToString().ToDecimal();
                var closePrice = 0;
                var high = kvp.Value["highPrice"].ToString().ToDecimal();
                var low = kvp.Value["lowPrice"].ToString().ToDecimal();
                var bid = kvp.Value["bidPrice"].ToString().ToDecimal();
                var ask = kvp.Value["askPrice"].ToString().ToDecimal();
                var volume = kvp.Value["totalVolume"].ToString().ToDecimal();
                stocks.Add(Models.Stock.New(aDateTime, name, openPrice, closePrice, high, low, bid, ask, volume));
            }
            return stocks;
        }

        public override async Task<decimal> GetSymbolPrice(string aSymbol, int anInterval) {
            return CandlestickBO.GetLatestByExchangeSymbol(Name, aSymbol).Close.ToDecimal();
        }
    }
}
