using BusinessObjects;
using DataTransfterObjects;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading.Tasks;
using Trader.Models.Oanda;

namespace Trader.Exchanges
{
    public class OandaExchange : Exchange
    {
        private const string EXCHANGE_NAME = "Oanda";
        public override string Name => EXCHANGE_NAME;
        private readonly string _apiKey = Environment.GetEnvironmentVariable("OANDA_API_TOKEN") ?? string.Empty;
        private readonly string _accountId = Environment.GetEnvironmentVariable("OANDA_ACCOUNT_ID") ?? string.Empty;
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
        private OandaExchange(AuthBO anAuthBO)
        {
            AuthBO = anAuthBO;
            _client = new HttpClient
            {
                BaseAddress = usePaper ? new Uri("https://api-fxpractice.oanda.com/") : new Uri("https://api-fxtrade.oanda.com/")
            };
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        }

        public OandaExchange()
        {
            _client = new HttpClient
            {
                BaseAddress = usePaper ? new Uri("https://api-fxpractice.oanda.com/") : new Uri("https://api-fxtrade.oanda.com/")
            };
            _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", _apiKey);
        }

        public override Task<bool> Convert(string aFromCurrency, string aToCurrency, decimal anAmount, Guid anActionId, bool isBuy, bool isTestMode, int aPrecision, int retryAttempt = 0)
        {
            throw new NotImplementedException();
        }

        public override Task<decimal> GetCurrentBalance(string aCurrency)
        {
            throw new NotImplementedException();
        }

        public override List<string> GetSymbols()
        {
            return _subscribedSymbols;
        }

        public static async Task<OandaExchange> AuthenticateNew(string aUsername)
        {
            var auth = AuthBO.GetByExchangeUsername(EXCHANGE_NAME, aUsername);
            return new OandaExchange(auth);
            if (auth != null) return new OandaExchange(auth);
            return null;
        }

        public override async Task GetCandlesAsync(string instrument, string granularity = "H1", int count = 25)
        {
            // Always pull the full window (cheap, and self-heals gaps / restarts / cold starts).
            var url = $"v3/instruments/{instrument}/candles?count={count}&granularity={granularity}&price=BAM";
            var response = await _client.GetAsync(url);
            var json = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                Console.WriteLine($"[ERROR] Failed to get candles for {instrument}: {json}");
                return;
            }

            var candles = JObject.Parse(json)["candles"]
                .Where(c => c["complete"]?.Value<bool>() == true)      // completed bars only
                .Select(c =>
                {
                    // same convention as Stream(): local time, seconds zeroed
                    var t = DateTime.Parse(c["time"]!.ToString()).ToLocalTime();
                    var open = new DateTime(t.Year, t.Month, t.Day, t.Hour, t.Minute, 0);

                    return new CandlestickTO
                    {
                        Symbol = instrument,
                        DateTimeOpen = open,
                        Opening = double.Parse(c["mid"]!["o"]!.ToString()),
                        High = double.Parse(c["mid"]!["h"]!.ToString()),
                        Low = double.Parse(c["mid"]!["l"]!.ToString()),
                        Closing = double.Parse(c["mid"]!["c"]!.ToString()),
                        Volume = int.Parse(c["volume"]!.ToString()),
                        Bid = double.Parse(c["bid"]!["c"]!.ToString()),
                        Ask = double.Parse(c["ask"]!["c"]!.ToString()),
                    };
                })
                .OrderBy(c => c.DateTimeOpen)
                .ToList();

            foreach (var candle in candles)
            {
                var candleBO = CandlestickBO.New(
                    EXCHANGE_NAME,
                    candle.Symbol,
                    candle.DateTimeOpen,
                    candle.DateTimeOpen.AddMinutes(60),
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

        public override async Task Stream()
        {
            foreach (var instrument in _subscribedSymbols)
            {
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

                        return new CandlestickTO
                        {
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

                foreach (var candle in candles)
                {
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

        public async Task<OandaPrice> GetCurrentPriceAsync(string instrument)
        {
            var url = $"v3/accounts/{_accountId}/pricing?instruments={instrument}";
            var response = await _client.GetAsync(url);
            var json = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                Console.WriteLine($"[ERROR] Failed to get price for {instrument}: {json}");
                return null;
            }

            var price = JObject.Parse(json)["prices"]?.FirstOrDefault();
            if (price == null)
            {
                Console.WriteLine($"[ERROR] No price returned for {instrument}: {json}");
                return null;
            }

            // OANDA stops quoting a tradeable price on weekends / instrument halts.
            if (price["tradeable"]?.Value<bool>() != true)
            {
                Console.WriteLine($"[FOREX] {instrument}: not currently tradeable (market closed/halted)");
                return null;
            }

            // RawBid/RawAsk = top-of-book (what the backtest measured, and what a 10k order fills at).
            // closeoutBid/closeoutAsk kept for reference — they walk the shallow demo book and read 2-8x wider.
            var bids = price["bids"] as JArray;
            var asks = price["asks"] as JArray;
            return new OandaPrice
            {
                Instrument = instrument,
                Bid = double.Parse(price["closeoutBid"]!.ToString()),   // keep for reference
                Ask = double.Parse(price["closeoutAsk"]!.ToString()),
                RawBid = bids?.Count > 0 ? double.Parse(bids[0]!["price"]!.ToString()) : 0,
                RawAsk = asks?.Count > 0 ? double.Parse(asks[0]!["price"]!.ToString()) : 0,
                Time = DateTime.Parse(price["time"]!.ToString()).ToLocalTime(),
            };
        }

        /// <summary>
        /// True if the account currently holds a net long or short position in the instrument.
        /// Returns null on API error — callers should SKIP (never guess) to avoid double-trading.
        /// Used to detect a broker-side SL/trailing-stop close before any bot-side exit.
        /// </summary>
        public async Task<bool?> HasOpenPositionAsync(string instrument)
        {
            var url = $"v3/accounts/{_accountId}/positions/{instrument}";
            var response = await _client.GetAsync(url);
            var json = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                Console.WriteLine($"[ERROR] position check {instrument}: {json}");
                return null;   // unknown — caller should skip, never guess
            }

            var pos = JObject.Parse(json)["position"];
            var longUnits = double.Parse(pos?["long"]?["units"]?.ToString() ?? "0", CultureInfo.InvariantCulture);
            var shortUnits = double.Parse(pos?["short"]?["units"]?.ToString() ?? "0", CultureInfo.InvariantCulture);
            return Math.Abs(longUnits) + Math.Abs(shortUnits) > 0;
        }

        /// <summary>
        /// Places a MARKET order. When stopLossDistance / trailingStopDistance (in PRICE units,
        /// e.g. 8 pips on EUR_USD = 0.0008) are supplied, OANDA attaches broker-enforced
        /// stop-loss / trailing-stop orders that trigger intrabar — independent of the bot loop.
        /// Closing orders pass neither and carry no stops.
        /// </summary>
        public async Task<OandaTradeResponse> ExecuteTradeAsync(
            string instrument, double units, bool isBuy,
            double? stopLossDistance = null, double? trailingStopDistance = null)
        {
            var url = $"v3/accounts/{_accountId}/orders";

            // JPY pairs quote to 3 dp, everything else to 5 dp. Distances must respect this precision.
            var fmt = instrument.EndsWith("_JPY", StringComparison.OrdinalIgnoreCase) ? "F3" : "F5";

            var order = new Dictionary<string, object>
            {
                ["units"] = (isBuy ? units : -units).ToString("F0", CultureInfo.InvariantCulture),
                ["instrument"] = instrument,
                ["timeInForce"] = "FOK", // Fill or kill
                ["type"] = "MARKET",
                ["positionFill"] = "DEFAULT"
            };

            if (stopLossDistance is > 0)
                order["stopLossOnFill"] = new Dictionary<string, object>
                {
                    ["distance"] = stopLossDistance.Value.ToString(fmt, CultureInfo.InvariantCulture),
                    ["timeInForce"] = "GTC"
                };

            if (trailingStopDistance is > 0)
                order["trailingStopLossOnFill"] = new Dictionary<string, object>
                {
                    ["distance"] = trailingStopDistance.Value.ToString(fmt, CultureInfo.InvariantCulture),
                    ["timeInForce"] = "GTC"
                };

            var content = new StringContent(JsonConvert.SerializeObject(new { order }), Encoding.UTF8, "application/json");

            var response = await _client.PostAsync(url, content);
            var responseJson = await response.Content.ReadAsStringAsync();

            if (!response.IsSuccessStatusCode)
            {
                Console.WriteLine($"[ERROR] Failed to place order: {responseJson}");
                return null;
            }

            return JsonConvert.DeserializeObject<OandaTradeResponse>(responseJson);
        }

        public override Task<decimal> GetSymbolPrice(string aSymbol, int anInterval)
        {
            throw new NotImplementedException();
        }
    }
}