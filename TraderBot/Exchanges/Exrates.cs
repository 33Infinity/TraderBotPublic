using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Trader.Models;
using Trader.Models.Exrates;
using Trader.Network.Requests;
using Trader.Utils;

namespace Trader.Exchanges {
    public class Exrates : Exchange {
        private const string BASE_URL = "https://api.exrates.me/v1/public";
        private const string EXCHANGE_NAME = "Exrates";
        public override string Name => EXCHANGE_NAME;
        public override List<Address> Addresses { get; }

        public override Task<decimal> GetCurrentBalance(string aCurrency) => throw new System.NotImplementedException();

        public override Task<decimal> GetSymbolPrice(string aSymbol, int anInterval) => throw new NotImplementedException();

        public override Task<bool> Convert(string aFromCurrency, string aToCurrency, decimal anAmount, Guid anActionId, bool isBuy, bool isTestMode, int aPrecision, int retryAttempt = 0) => throw new System.NotImplementedException();

        public override Task<Transfer> Transfer(Transfer aTransfer, Exchange anExchange) => throw new System.NotImplementedException();

        private static List<string> SupportedProductIds { get; } = new List<string> {"BTCUSD"};
        public static Exrates AuthenticateNew() => new Exrates();
        public override async Task<List<Coin>> GetCoins() {
            var coins = new List<Coin>();
            foreach (var supportedProduct in SupportedProductIds) {
                var name = supportedProduct.Replace("USD", "");
                var coin = new Coin {
                    DisplayName = name,
                    Name = name,
                    Exchange = EXCHANGE_NAME,
                    Tradable = true
                };
                var ticker = await GetTicker(supportedProduct);
                coin.Price = ticker.data.last.ToDecimal();
                coins.Add(coin);
            }
            return coins;
        }

        public override string GetDepositAddress(string aCurrencyType) => throw new System.NotImplementedException();

        private string BuildTickerUrl(string aProductId) => $"{BASE_URL}/{Endpoints.TICKER}?{Endpoints.PAIR}={aProductId}";

        private async Task<Ticker> GetTicker(string aProductId) {
            var tickerRequest = Request.CreateRequestWithAgent(BuildTickerUrl(aProductId), RequestMethods.GET);
            return await Request.Get<Ticker>(tickerRequest);
        }

        private static class Endpoints {
            public const string TICKER = "ticker";
            public const string PAIR = "pair";
        }
    }
}