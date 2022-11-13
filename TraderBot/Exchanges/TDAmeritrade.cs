using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using BinanceExchange.API.Models.Request;
using BinanceExchange.API.Models.Response;
using BusinessObjects;
using Microsoft.Net.Http.Headers;
using Trader.Models.TDAmeritrade;
using Trader.Network.Requests;
using Trader.Utils;
using System.Web;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Utilities;
using System.ComponentModel;

namespace Trader.Exchanges {
    public class TDAmeritrade : Exchange {
        private class HeaderNames {
            public const string AUTHORIZATION = "Authorization";
        }
        private const string BASE_URL = "https://api.tdameritrade.com";
        private const string EXCHANGE_NAME = "TDAmeritrade";
        private const string APIKEYSUFFIX = "@AMER.OAUTHAP";
        public override string Name => EXCHANGE_NAME;
        public override bool IsCrypto => false;
        private AuthBO AuthBO { get; }
        public static async Task<TDAmeritrade> AuthenticateNew(string aUsername) {
            var auth = AuthBO.GetByExchangeUsername(EXCHANGE_NAME, aUsername);
            if (auth != null) return new TDAmeritrade(auth);
            return null;
        }

        private TDAmeritrade(AuthBO anAuthBO) {
            AuthBO = anAuthBO;
        }

        public override async Task<CandlestickChartBO> GetCandleStickData(string aSymbol, DateTime? aStartTime, int anIntervalInMinutes, int aPrecision) {
            var candlesticks = await GetCandleSticks(aSymbol, aStartTime, anIntervalInMinutes, aPrecision);
            return CandlestickChartBO.New(aSymbol, candlesticks, aPrecision, anIntervalInMinutes);
        }

        public override async Task<List<CandlestickBO>> GetCandleSticks(string aSymbol, DateTime? aStartTime, int anIntervalInMinutes, int aPrecision) {
            WebRequest request = null;
            try {
                //var test = DateTimeOffset.FromUnixTimeMilliseconds(1664544600000).LocalDateTime;
                //var localTime = new DateTime(DateTime.Now.Year, DateTime.Now.Month -1, 30, 6, 30, 0, DateTimeKind.Local);
                //var utcTime = TimeZoneInfo.ConvertTimeToUtc(localTime);

                //var computedStartEpoch = new DateTimeOffset(utcTime).ToUnixTimeMilliseconds();
                //var computedEndEpoch = new DateTimeOffset(utcTime.AddHours(8)).ToUnixTimeMilliseconds();
                //var epoch = 1664544600000;
                ////          1664544600000

                var bos = new List<CandlestickBO>();
                //var startDate = new DateTimeOffset(new DateTime(DateTime.Now.Year, DateTime.Now.Month, DateTime.Now.Day, 6, 30, 0, DateTimeKind.Utc)).ToUnixTimeSeconds();
                var startDate = new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(new DateTime(DateTime.Now.Year, DateTime.Now.Month, DateTime.Now.Day, 6, 30, 0, DateTimeKind.Local))).ToUnixTimeMilliseconds();
                var endDate = startDate + 25200000 + 1800000;
                var url = $"{BASE_URL}/v1/marketdata/{aSymbol}/pricehistory?apikey={AuthBO.ApiKey}&periodType=day&frequencyType=minute&frequency=1&endDate={endDate}&startDate={startDate}&needExtendedHoursData=false";
                //var url = $"{BASE_URL}/v1/marketdata/{aSymbol}/pricehistory?apikey={AuthBO.ApiKey}&periodType=day&period=1&frequencyType=minute&frequency=1&endDate={1664604000}&startDate={1664521200}&needExtendedHoursData=false";
                request = Request.CreateHeaderLessRequest(url, RequestMethods.GET);
                Request.AddHeader(request, HeaderNames.AUTHORIZATION, $"Bearer {AuthBO.AccessToken}");
                try {
                    var response = await Request.Get<PriceHistory>(request);
                    if(response == null) {
                        await RefreshAccessToken();
                        Request.AddHeader(request, HeaderNames.AUTHORIZATION, $"Bearer {AuthBO.AccessToken}");
                        response = await Request.Get<PriceHistory>(request);
                    }
                    foreach (var candle in response.candles) {
                        bos.Add(CandlestickBO.New(Name, aSymbol, candle.datetime.ToEpoch(), ((candle.datetime + anIntervalInMinutes * 60000).ToEpoch()), candle.open, candle.close, candle.low, candle.high, candle.volume, 0, 0, 0, 0));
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

        private async Task RefreshAccessToken() {
            var postData = new Dictionary<string, string>{
                { "grant_type", "refresh_token"},
                { "refresh_token", AuthBO.RefreshToken},
                { "client_id", AuthBO.ApiKey},
            };
            var content = new FormUrlEncodedContent(postData);
            var url = $"{BASE_URL}/v1/oauth2/token";
            var response = await Request.Post(url, content);
            var accessToken = JObject.Parse(response).SelectToken("access_token").ToString();
            AuthBO.UpdateAccessToken(accessToken);
            AuthBO.AccessToken = accessToken;
        }

        public override async Task<bool> Convert(string aFromCurrency, string aToCurrency, decimal anAmount, Guid anActionId, bool isBuy, bool isTestMode, int aPrecision, int retryAttempt = 0) {
            return true;
        }

        public override async Task<decimal> GetCurrentBalance(string aCurrency) {
            return 20000;
        }

        public override async Task<List<Models.Stock>> GetSymbolPrices(List<string> someSymbols, DateTime aDateTime) {
            var stocks = new List<Models.Stock>();
            var urlEncodedSymbols = HttpUtility.UrlEncode(string.Join(",", someSymbols));
            var url = $"{BASE_URL}/v1/marketdata/quotes?symbol={urlEncodedSymbols}";
            var request = Request.CreateHeaderLessRequest(url, RequestMethods.GET);
            Request.AddHeader(request, HeaderNames.AUTHORIZATION, $"Bearer {AuthBO.AccessToken}");
            var response = await Request.Get(request);
            if (response == null) {
                await RefreshAccessToken();
                Request.AddHeader(request, HeaderNames.AUTHORIZATION, $"Bearer {AuthBO.AccessToken}");
                response = await Request.Get(request);
            }
            var jObj = JObject.Parse(response);
            foreach (var x in jObj) {
                var name = x.Key;
                var value = x.Value;
                var lastPrice = value.SelectToken($".lastPrice");
                if (lastPrice == null) continue;
                var openPrice = value.SelectToken($".openPrice").ToString().ToDecimal();
                //var closePrice = value.SelectToken($".closePrice").ToString().ToDecimal();
                var closePrice = value.SelectToken($".regularMarketLastPrice").ToString().ToDecimal();
                var high = value.SelectToken($".highPrice").ToString().ToDecimal();
                var low = value.SelectToken($".lowPrice").ToString().ToDecimal();
                var bid = value.SelectToken($".bidPrice").ToString().ToDecimal();
                var ask = value.SelectToken($".askPrice").ToString().ToDecimal();
                var volume = value.SelectToken($".totalVolume").ToString().ToDecimal();
                stocks.Add(Models.Stock.New(aDateTime, name, openPrice, closePrice, high, low, bid, ask, volume));
            }
            return stocks;
        }
        public override async Task<decimal> GetSymbolPrice(string aSymbol, int anInterval) {
            //var url = $"{BASE_URL}/v1/marketdata/{aSymbol}/quotes";
            //var request = Request.CreateHeaderLessRequest(url, RequestMethods.GET);
            //Request.AddHeader(request, HeaderNames.AUTHORIZATION, $"Bearer {AuthBO.AccessToken}");
            //var response = await Request.Get(request);
            //if (response == null) {
            //    await RefreshAccessToken();
            //    Request.AddHeader(request, HeaderNames.AUTHORIZATION, $"Bearer {AuthBO.AccessToken}");
            //    response = await Request.Get(request);
            //}
            //var token = JObject.Parse(response).SelectToken($".*.regularMarketLastPrice");
            //if (token == null) return 0;
            //return token.ToString().ToDecimal();
            return CandlestickBO.GetLatestByExchangeSymbol(Name, aSymbol).Close.ToDecimal();
        }
    }
}
