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
    public class Alpaca : Exchange
    {
        private const string API_KEY = "***REMOVED***";
        private const string API_SECRET = "***REMOVED***";
        private const string EXCHANGE_NAME = "Alpaca";
        private static readonly string WebSocketUrl = "wss://stream.data.alpaca.markets/v2/iex";

        private AuthBO AuthBO { get; }

        public override string Name => EXCHANGE_NAME;

        public static async Task<Alpaca> AuthenticateNew(string aUsername)
        {
            var auth = AuthBO.GetByExchangeUsername(EXCHANGE_NAME, aUsername);
            if (auth != null) return new Alpaca(auth);
            return null;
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

        private Alpaca(AuthBO anAuthBO)
        {
            AuthBO = anAuthBO;
        }
    }
}
