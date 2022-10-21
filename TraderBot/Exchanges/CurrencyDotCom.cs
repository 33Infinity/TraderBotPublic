using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Trader.Models;
using Trader.Models.CurrencyDotCom;
using Trader.Network.Requests;
using Trader.Utils;

namespace Trader.Exchanges {
    public class CurrencyDotCom : Exchange {
        private const string BASE_URL = "https://marketcap.backend.currency.com/api/v1";
        private const string EXCHANGE_NAME = "Currency.com";
        public override string Name => EXCHANGE_NAME;
        public override List<Address> Addresses { get; }

        private string BuildMarketDataUrl => $"{BASE_URL}/{Endpoints.SUMMARY}";

        public override Task<decimal> GetCurrentBalance(string aCurrency) => throw new NotImplementedException();

        public override Task<decimal> GetSymbolPrice(string aSymbol, int anInterval) => throw new NotImplementedException();

        public override Task<bool> Convert(string aFromCurrency, string aToCurrency, decimal anAmount, Guid anActionId, bool isBuy, bool isTestMode, int aPrecision, int retryAttempt = 0) => throw new NotImplementedException();

        public override Task<Transfer> Transfer(Transfer aTransfer, Exchange anExchange) => throw new NotImplementedException();

        public static CurrencyDotCom AuthenticateNew() => new CurrencyDotCom();

        public override async Task<List<Coin>> GetCoins() {
            var coins = new List<Coin>();
            try {
                var marketData = await GetMarketData();
                var btcusdCoin = new Coin {
                    DisplayName = "BTC",
                    Name = "BTC",
                    Exchange = EXCHANGE_NAME,
                    Tradable = true,
                    Price = marketData.data.BTCUSD.last.ToDecimal()
                };
                coins.Add(btcusdCoin);
                return coins;
            } catch {
                Console.WriteLine("Failed to get price for " + EXCHANGE_NAME);
            }
            return coins;
        }

        public override string GetDepositAddress(string aCurrencyType) => throw new NotImplementedException();

        private async Task<MarketData> GetMarketData() {
            var marketDataRequest = Request.CreateRequestWithAgent(BuildMarketDataUrl, RequestMethods.GET);
            return await Request.Get<MarketData>(marketDataRequest, "/");
        }

        private static class Endpoints {
            public const string SUMMARY = "summary";
        }
    }
}