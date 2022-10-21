using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Trader.Models;
using Trader.Models.Bitso;
using Trader.Network.Requests;
using Trader.Utils;

namespace Trader.Exchanges {
    public class Bitso : Exchange {
        private const string BASE_URL = "https://api.bitso.com/v3";
        private const string EXCHANGE_NAME = "Bitso";
        public override string Name => EXCHANGE_NAME;
        public override List<Address> Addresses { get; }

        public override Task<decimal> GetCurrentBalance(string aCurrency) => throw new System.NotImplementedException();

        public override Task<decimal> GetSymbolPrice(string aSymbol, int anInterval) => throw new NotImplementedException();

        public override Task<bool> Convert(string aFromCurrency, string aToCurrency, decimal anAmount, Guid anActionId, bool isBuy, bool isTestMode, int aPrecision, int retryAttempt = 0) => throw new System.NotImplementedException();

        public override Task<Transfer> Transfer(Transfer aTransfer, Exchange anExchange) => throw new System.NotImplementedException();

        private static List<string> SupportedProductIds { get; } = new List<string> {"btc_usd"};

        public static Bitso AuthenticateNew() => new Bitso();

        public override async Task<List<Coin>> GetCoins() {
            var coins = new List<Coin>();
            foreach (var supportedProduct in SupportedProductIds) {
                var name = supportedProduct.FirstStringFromSplit('_').ToUpper();
                var ticker = await GetTicker(supportedProduct);
                if (ticker == null) continue;
                var coin = new Coin {
                    DisplayName = name,
                    Name = name,
                    Exchange = EXCHANGE_NAME,
                    Tradable = true,
                    Price = ticker.payload.last.ToDecimal()
                };
                coins.Add(coin);
            }
            return coins;
        }

        public override string GetDepositAddress(string aCurrencyType) {
            throw new System.NotImplementedException();
        }

        private string BuildTickerUrl(string aProductId) => $"{BASE_URL}/{Endpoints.TICKER}?{ParameterNames.BOOK}={aProductId}";

        private Task<Ticker> GetTicker(string aProductId) {
            var tickerRequest = Request.CreateRequestWithAgent(BuildTickerUrl(aProductId), RequestMethods.GET);
            return Request.Get<Ticker>(tickerRequest);
        }

        private static class Endpoints {
            public const string TICKER = "ticker";
        }

        private static class ParameterNames {
            public const string BOOK = "book";
        }
    }
}