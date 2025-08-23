using BusinessObjects;
using DataTransfterObjects;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Trader.Models.Oanda;
using Trader.Utils;
using WebSocketSharp;

namespace Trader.Exchanges {
    public class OandaExchange : Exchange {
        private const string EXCHANGE_NAME = "Oanda";
        public override string Name => EXCHANGE_NAME;
        private readonly string _apiKey = "***REMOVED***";
        private readonly string _accountId = "***REMOVED***";
        private readonly HttpClient _client;
        private readonly Dictionary<string, DateTime> _latestCandleTimestamps = new();
        private const bool usePaper = true;
        private static readonly List<string> _subscribedSymbols = new()
        {
            "EUR_USD", // Euro / US Dollar
            "GBP_USD", // British Pound / US Dollar
            "USD_JPY", // US Dollar / Japanese Yen
            "USD_CHF", // US Dollar / Swiss Franc
            "AUD_USD", // Australian Dollar / US Dollar
            "USD_CAD", // US Dollar / Canadian Dollar
            "NZD_USD", // New Zealand Dollar / US Dollar
            "EUR_JPY", // Euro / Japanese Yen
            "GBP_JPY", // British Pound / Japanese Yen
            "USD_MXN", // US Dollar / Mexican Peso
        };

        private AuthBO AuthBO { get; }
        private OandaExchange(AuthBO anAuthBO) {
            AuthBO = anAuthBO;
            _client = new HttpClient {
                BaseAddress = usePaper ? new Uri("https://api-fxpractice.oanda.com/") : new Uri("https://api-fxtrade.oanda.com/")
            };
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        }

        public OandaExchange() {
            _client = new HttpClient {
                BaseAddress = usePaper ? new Uri("https://api-fxpractice.oanda.com/") : new Uri("https://api-fxtrade.oanda.com/")
            };
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        }

        public override Task<bool> Convert(string aFromCurrency, string aToCurrency, decimal anAmount, Guid anActionId, bool isBuy, bool isTestMode, int aPrecision, int retryAttempt = 0) {
            throw new NotImplementedException();
        }

        public override Task<decimal> GetCurrentBalance(string aCurrency) {
            throw new NotImplementedException();
        }

        public override Task<decimal> GetSymbolPrice(string aSymbol, int anInterval) {
            throw new NotImplementedException();
        }

        public static async Task<OandaExchange> AuthenticateNew(string aUsername) {
            var auth = AuthBO.GetByExchangeUsername(EXCHANGE_NAME, aUsername);
            return new OandaExchange(auth);
            if (auth != null) return new OandaExchange(auth);
            return null;
        }

        public override async Task Stream() {
            foreach (var instrument in _subscribedSymbols) {
                string url = $"v3/instruments/{instrument}/candles?count=30&granularity=M1&price=BAM";
                var response = await _client.GetAsync(url);
                var jsonResponse = await response.Content.ReadAsStringAsync();
                var jObj = JObject.Parse(jsonResponse);

                var lastSaved = _latestCandleTimestamps.TryGetValue(instrument, out var lastTime)
                    ? lastTime
                    : DateTime.MinValue;

                var candles = jObj["candles"]
                    .Where(c => c["complete"]?.Value<bool>() == true)
                    .Select(c => {
                        var startTimeRaw = DateTime.Parse(c["time"]!.ToString()).ToLocalTime();
                        var startTime = new DateTime(startTimeRaw.Year, startTimeRaw.Month, startTimeRaw.Day, startTimeRaw.Hour, startTimeRaw.Minute, 0);

                        return new CandlestickTO {
                            Symbol = instrument,
                            DateTimeOpen = startTime,
                            Opening = double.Parse(c["mid"]["o"].ToString()),
                            High = double.Parse(c["mid"]["h"].ToString()),
                            Low = double.Parse(c["mid"]["l"].ToString()),
                            Closing = double.Parse(c["mid"]["c"].ToString()),
                            Volume = int.Parse(c["volume"].ToString()),
                            Bid = double.Parse(c["bid"]["c"].ToString()),
                            Ask = double.Parse(c["ask"]["c"].ToString()),
                        };
                    })
                    .Where(c => c.DateTimeOpen > lastSaved)
                    .OrderBy(c => c.DateTimeOpen)
                    .ToList();

                foreach (var candle in candles) {
                    var candleBO = CandlestickBO.New(
                        EXCHANGE_NAME,
                        candle.Symbol,
                        candle.DateTimeOpen,
                        candle.DateTimeOpen.AddMinutes(1),
                        candle.Opening,
                        candle.Closing,
                        candle.Low,
                        candle.High,
                        candle.Volume,
                        candle.Bid,
                        candle.Ask,
                        0, 0
                    );

                    candleBO.Save();
                    _latestCandleTimestamps[instrument] = candle.DateTimeOpen;
                }
            }
        }


        public async Task<OandaTradeResponse> ExecuteTradeAsync(string instrument, double units, bool isBuy) {
            var url = $"v3/accounts/{_accountId}/orders";
            var side = isBuy ? "BUY" : "SELL";

            var orderPayload = new {
                order = new {
                    units = isBuy ? units.ToString() : (-units).ToString(),
                    instrument = instrument,
                    timeInForce = "FOK", // Fill or kill
                    type = "MARKET",
                    positionFill = "DEFAULT"
                }
            };

            var content = new StringContent(JsonConvert.SerializeObject(orderPayload), Encoding.UTF8, "application/json");

            var response = await _client.PostAsync(url, content);
            var responseJson = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode) {
                Console.WriteLine($"[ERROR] Failed to place order: {responseJson}");
                return null;
            }

            return JsonConvert.DeserializeObject<OandaTradeResponse>(responseJson);
        }
    }
}
