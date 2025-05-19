using System;
using Alpaca.Markets;
using System.Threading.Tasks;
using BusinessObjects;
using System.Net.Sockets;
using TDAmeritradeApi.Client.Models.AccountsAndTrading;
using System.Net.WebSockets;
using System.Text;
using System.Threading;

namespace Trader.Exchanges
{
    public class AlpacaExchange : Exchange
    {
        private const string API_KEY = "***REMOVED***";
        private const string API_SECRET = "***REMOVED***";
        private const string EXCHANGE_NAME = "Alpaca";
        private static readonly string WebSocketUrl = "wss://stream.data.alpaca.markets/v2/iex";
        private readonly IAlpacaTradingClient _tradingClient;
        private const bool usePaper = true;

        private AuthBO AuthBO { get; }

        public override string Name => EXCHANGE_NAME;

        public static async Task<AlpacaExchange> AuthenticateNew(string aUsername)
        {
            var auth = AuthBO.GetByExchangeUsername(EXCHANGE_NAME, aUsername);
            if (auth != null) return new AlpacaExchange(auth);
            return null;
        }

        public AlpacaExchange() {
            var environment = usePaper ? Environments.Paper : Environments.Live;
            _tradingClient = Alpaca.Markets.Environments.Paper.GetAlpacaTradingClient(new SecretKey(API_KEY, API_SECRET));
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
            //var alpacaDataStreamingClient = Environments.Paper.GetAlpacaDataStreamingClient(new SecretKey(API_KEY, API_SECRET));
            //var alpacaDataStreamingClientLive = Environments.Live.GetAlpacaDataStreamingClient(new SecretKey(API_KEY, API_SECRET));



            //await alpacaDataStreamingClient.ConnectAndAuthenticateAsync();
            //Console.WriteLine("Alpaca streaming client opened.");
            //var subscription = alpacaDataStreamingClient.GetMinuteBarSubscription("AAPL");
            //subscription.Received += async bar =>
            //{
            //    Console.WriteLine($"Trade received for the {bar.Symbol} contract");
            //};

            //await alpacaDataStreamingClient.SubscribeAsync(subscription);

            using (var client = new ClientWebSocket())
            {
                // Set up headers for authentication
                //client.Options.SetRequestHeader("APCA-API-KEY-ID", API_KEY);
                //client.Options.SetRequestHeader("APCA-API-SECRET-KEY", API_SECRET);

                // Connect to the WebSocket server
                await client.ConnectAsync(new Uri(WebSocketUrl), CancellationToken.None);

                // Authenticate by sending the authentication JSON
                await SendAuthentication(client);

                // Subscribe to specific channels
                await SubscribeChannels(client);

                // Receive and process WebSocket messages
                await ReceiveAndProcessMessages(client);
            }
        }

        private static async Task ReceiveAndProcessMessages(ClientWebSocket client)
        {
            var buffer = new byte[1024];
            var messageBuffer = new StringBuilder();

            while (client.State == WebSocketState.Open)
            {
                WebSocketReceiveResult result;
                do
                {
                    result = await client.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
                    messageBuffer.Append(Encoding.UTF8.GetString(buffer, 0, result.Count));
                } while (!result.EndOfMessage);

                if (result.MessageType == WebSocketMessageType.Text)
                {
                    // Process and display the received message
                    Console.WriteLine("Received message: " + messageBuffer.ToString());
                }

                // Clear the message buffer for the next message
                messageBuffer.Clear();
            }
        }

        private async Task SendAuthentication(ClientWebSocket client)
        {
            var authJson = "{\"action\": \"auth\", \"key\": \"" + API_KEY + "\", \"secret\": \"" + API_SECRET + "\"}";
            var buffer = new ArraySegment<byte>(Encoding.UTF8.GetBytes(authJson));

            await client.SendAsync(buffer, WebSocketMessageType.Text, true, CancellationToken.None);
        }

        private static async Task SubscribeChannels(ClientWebSocket client)
        {
            var subscribeJson = "{\"action\":\"subscribe\",\"trades\":[\"AAPL\"],\"quotes\":[\"AMD\",\"CLDR\"],\"bars\":[\"*\"]}";
            var buffer = new ArraySegment<byte>(Encoding.UTF8.GetBytes(subscribeJson));

            await client.SendAsync(buffer, WebSocketMessageType.Text, true, CancellationToken.None);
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
