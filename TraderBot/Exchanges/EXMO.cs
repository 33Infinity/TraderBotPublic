using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Trader.Models;
using Trader.Models.EXMO;
using Trader.Network.Requests;
using Trader.Utils;

namespace Trader.Exchanges {
    public class EXMO : Exchange {
        private const string BASE_URL = "https://api.exmo.com/v1.1";
        private const string EXCHANGE_NAME = "EXMO";
        public override string Name => EXCHANGE_NAME;
        public override List<Address> Addresses { get; }

        public override Task<decimal> GetCurrentBalance(string aCurrency) => throw new System.NotImplementedException();

        public override Task<decimal> GetSymbolPrice(string aSymbol, int anInterval) => throw new NotImplementedException();

        public override Task<bool> Convert(string aFromCurrency, string aToCurrency, decimal anAmount, Guid anActionId, bool isBuy, bool isTestMode, int aPrecision, int retryAttempt = 0) => throw new System.NotImplementedException();

        public override Task<Transfer> Transfer(Transfer aTransfer, Exchange anExchange) => throw new System.NotImplementedException();

        public static EXMO AuthenticateNew() => new EXMO();
        public override async Task<List<Coin>> GetCoins() {
            var coins = new List<Coin>();
            var coin = new Coin {
                DisplayName = "BTC",
                Name = "BTC",
                Exchange = EXCHANGE_NAME,
                Tradable = true
            };
            var ticker = await GetTicker();
            coin.Price = ticker.BTC_USD.last_trade.ToDecimal();
            coins.Add(coin);
            return coins;
        }

        public override string GetDepositAddress(string aCurrencyType) => throw new System.NotImplementedException();

        private string BuildTickerUrl() => $"{BASE_URL}/{Endpoints.TICKER}";

        private async Task<Ticker> GetTicker() {
            var tickerRequest = Request.CreateRequestWithAgent(BuildTickerUrl(), RequestMethods.GET);
            return await Request.Get<Ticker>(tickerRequest);
        }

        private static class Endpoints {
            public const string TICKER = "ticker";
        }
    }
}