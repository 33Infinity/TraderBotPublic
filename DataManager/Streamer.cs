using System;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;

namespace DataManager {
    public class Streamer {
        static async Task Main(string[] args) {
            using (ClientWebSocket client = new ClientWebSocket()) {
                // Connect to the WebSocket API
                Uri uri = new Uri("wss://ws.tdameritrade.com/ws");
                await client.ConnectAsync(uri, CancellationToken.None);

                // Send authentication request
                string accessToken = "YOUR_ACCESS_TOKEN"; // Replace with your TD Ameritrade access token
                string request = $"{{\"requests\":[{{\"service\":\"ADMIN\",\"command\":\"LOGIN\",\"account\":\"{accessToken}\"}}]}}";
                await SendWebSocketMessage(client, request);

                // Subscribe to multiple stock symbols
                string[] symbols = { "AAPL", "GOOGL", "MSFT" }; // Replace with your desired stock symbols
                foreach (string symbol in symbols) {
                    string subscribeRequest = $"{{\"requests\":[{{\"service\":\"QUOTE\",\"command\":\"SUBS\",\"requestid\":\"{Guid.NewGuid()}\",\"account\":\"{accessToken}\",\"source\":\"D\",\"parameters\":{{\"keys\":\"{symbol}\"}}}}]}}";
                    await SendWebSocketMessage(client, subscribeRequest);
                }

                // Start receiving data
                while (true) {
                    string response = await ReceiveWebSocketMessage(client);
                    Console.WriteLine(response); // Handle the received data as per your requirement
                }
            }
        }

        static async Task SendWebSocketMessage(ClientWebSocket client, string message) {
            byte[] buffer = System.Text.Encoding.UTF8.GetBytes(message);
            await client.SendAsync(new ArraySegment<byte>(buffer), WebSocketMessageType.Text, true, CancellationToken.None);
        }

        static async Task<string> ReceiveWebSocketMessage(ClientWebSocket client) {
            byte[] buffer = new byte[1024];
            var result = await client.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
            return System.Text.Encoding.UTF8.GetString(buffer, 0, result.Count);
        }
    }

}
