using System;
using Alpaca.Markets;
using System.Threading.Tasks;
using BusinessObjects;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Text.Json;
using System.Collections.Generic;
using DataAccessObjects;
using DataTransfterObjects;

namespace Trader.Exchanges
{
    public class AlpacaExchange : Exchange
    {
        private static readonly string API_KEY = Environment.GetEnvironmentVariable("ALPACA_API_KEY") ?? string.Empty;
        private static readonly string API_SECRET = Environment.GetEnvironmentVariable("ALPACA_API_SECRET") ?? string.Empty;
        private const string EXCHANGE_NAME = "Alpaca";
        private static readonly string WebSocketUrl = "wss://stream.data.alpaca.markets/v2/sip";
        private readonly IAlpacaTradingClient _tradingClient;
        private readonly IAlpacaDataClient _dataClient;
        private const bool usePaper = true;
        private static readonly List<string> _subscribedSymbols = new() {
            "AAPL", "ABNB", "ADBE", "AMD", "AMZN", "BABA", "BAC", "BA", "CMCSA", "COIN",
            "CRM", "CSCO", "DIS", "ETSY", "F", "FISV", "GE", "GILD", "GM", "GOOGL",
            "HOOD", "IBM", "INTC", "JPM", "KO", "MA", "MRK", "MRNA", "MSFT", "MU",
            "NFLX", "NVDA", "ORCL", "PEP", "PFE", "PINS", "PLTR", "PYPL", "QCOM", "ROKU",
            "SBUX", "SHOP", "SQ", "T", "TGT", "TXN", "UBER", "VRT", "VZ", "WFC", "WMT", "ZM"
        };
        private readonly Dictionary<string, DateTime> _latestCandleTimestamps = new();

        private AuthBO AuthBO { get; }

        public override string Name => EXCHANGE_NAME;

        public static async Task<AlpacaExchange> AuthenticateNew(string aUsername)
        {
            var auth = AuthBO.GetByExchangeUsername(EXCHANGE_NAME, aUsername);
            return new AlpacaExchange(auth);
            if (auth != null) return new AlpacaExchange(auth);
            return null;
        }

        public AlpacaExchange() {
            var environment = usePaper ? Environments.Paper : Environments.Live;
            _tradingClient = environment.GetAlpacaTradingClient(new SecretKey(API_KEY, API_SECRET));
            _dataClient = environment.GetAlpacaDataClient(new SecretKey(API_KEY, API_SECRET));
        }

        public async Task<IQuote> GetLatestQuoteAsync(string symbol) {
            return await _dataClient.GetLatestQuoteAsync(new LatestMarketDataRequest(symbol));
        }

        public async Task<IOrder> ExecuteTradeAsync(string symbol, decimal quantity, bool isBuy) {
            try {
                var orderSide = isBuy ? OrderSide.Buy : OrderSide.Sell;
                var orderQuantity = OrderQuantity.Fractional(quantity);
                var order = await _tradingClient.PostOrderAsync(
                    OrderSide.Buy.Equals(orderSide)
                        ? MarketOrder.Buy(symbol, orderQuantity)
                        : MarketOrder.Sell(symbol, orderQuantity)
                );

                Console.WriteLine($"[{order.OrderType}] {orderSide} {quantity} {symbol} @ market – Order ID: {order.ClientOrderId}");

                // Polling until the order is filled
                IOrder finalOrder = null;
                var orderId = order.OrderId;
                int maxAttempts = 20;
                int delayMs = 1000;

                for (int attempt = 0; attempt < maxAttempts; attempt++) {
                    finalOrder = await _tradingClient.GetOrderAsync(orderId);
                    if (finalOrder.OrderStatus == OrderStatus.Filled) {
                        Console.WriteLine($"[FILLED] {symbol} - Filled Quantity: {finalOrder.FilledQuantity}");
                        return finalOrder;
                    }

                    if (finalOrder.OrderStatus == OrderStatus.Canceled || finalOrder.OrderStatus == OrderStatus.Rejected) {
                        Console.WriteLine($"[FAILED] {symbol} - Status: {finalOrder.OrderStatus}");
                        return finalOrder;
                    }

                    await Task.Delay(delayMs);
                }

                Console.WriteLine($"[TIMEOUT] Order for {symbol} not filled after {maxAttempts} seconds.");
                return finalOrder;
            }
            catch (Exception ex) {
                Console.WriteLine($"[ERROR] Failed to execute trade for {symbol}: {ex.Message}");
                return null;
            }
        }


        public override async Task Stream()
        {

            using (var client = new ClientWebSocket())
            {
                await client.ConnectAsync(new Uri(WebSocketUrl), CancellationToken.None);
                await SendAuthentication(client);
                await SubscribeToBars(client);
                await ReceiveAndStoreBars(client);
            }
        }

        private async Task SendAuthentication(ClientWebSocket client)
        {
            var authJson = "{\"action\": \"auth\", \"key\": \"" + API_KEY + "\", \"secret\": \"" + API_SECRET + "\"}";
            var buffer = new ArraySegment<byte>(Encoding.UTF8.GetBytes(authJson));
            await client.SendAsync(buffer, WebSocketMessageType.Text, true, CancellationToken.None);
        }

        private async Task SubscribeToBars(ClientWebSocket client) {
            var subscribeJson = JsonSerializer.Serialize(new {
                action = "subscribe",
                bars = _subscribedSymbols
            });
            var buffer = new ArraySegment<byte>(Encoding.UTF8.GetBytes(subscribeJson));
            await client.SendAsync(buffer, WebSocketMessageType.Text, true, CancellationToken.None);
        }

        private async Task ReceiveAndStoreBars(ClientWebSocket client) {
            var buffer = new byte[4096];
            var messageBuffer = new StringBuilder();

            while (client.State == WebSocketState.Open) {
                WebSocketReceiveResult result;
                do {
                    result = await client.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
                    messageBuffer.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                } while (!result.EndOfMessage);

                if (result.MessageType == WebSocketMessageType.Text) {
                    try {
                        var json = messageBuffer.ToString();
                        var barEvents = JsonSerializer.Deserialize<List<JsonElement>>(json);

                        foreach (var evt in barEvents) {
                            if (evt.GetProperty("T").GetString() == "b") {
                                var symbol = evt.GetProperty("S").GetString();
                                var startTimeRaw = DateTime.Parse(evt.GetProperty("t").GetString()).ToLocalTime();
                                var startTime = new DateTime(startTimeRaw.Year, startTimeRaw.Month, startTimeRaw.Day, startTimeRaw.Hour, startTimeRaw.Minute, 0);

                                if (_latestCandleTimestamps.TryGetValue(symbol, out var lastTime) && lastTime >= startTime)
                                    continue;

                                var candle = CandlestickBO.New(
                                    EXCHANGE_NAME,
                                    symbol,
                                    startTime,
                                    startTime.AddMinutes(1),
                                    evt.GetProperty("o").GetDouble(),
                                    evt.GetProperty("c").GetDouble(),
                                    evt.GetProperty("l").GetDouble(),
                                    evt.GetProperty("h").GetDouble(),
                                    evt.GetProperty("v").GetInt64(),
                                    0, 0, 0, 0
                                );

                                candle.Save();
                                _latestCandleTimestamps[symbol] = startTime;
                            }
                        }

                    }
                    catch (Exception ex) {
                        Console.WriteLine($"[ERROR] Failed to parse bar: {ex.Message}");
                    }
                }

                messageBuffer.Clear();
            }
        }

        public override Task<decimal> GetCurrentBalance(string aCurrency)
        {
            throw new NotImplementedException();
        }

        public override Task<decimal> GetSymbolPrice(string aSymbol, int anInterval)
        {
            throw new NotImplementedException();
        }

        public override Task<bool> Convert(string aFromCurrency, string aToCurrency, decimal anAmount, Guid anActionId, bool isBuy, bool isTestMode, int aPrecision, int retryAttempt = 0)
        {
            throw new NotImplementedException();
        }

        private AlpacaExchange(AuthBO anAuthBO)
        {
            AuthBO = anAuthBO;
        }
    }
}
