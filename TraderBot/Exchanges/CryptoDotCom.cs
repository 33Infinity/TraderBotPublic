using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Trader.Models;
using Trader.Models.CryptoDotCom;
using Trader.Network.Requests;
using Trader.Utils;

namespace Trader.Exchanges {
    public class CryptoDotCom : Exchange {
        private const string BASE_URL = "https://api.crypto.com/v2";
        private const string EXCHANGE_NAME = "Crypto.com";
        public override string Name => EXCHANGE_NAME;
        public override List<Address> Addresses { get; }

        public override Task<decimal> GetCurrentBalance(string aCurrency) => throw new System.NotImplementedException();

        public override Task<decimal> GetSymbolPrice(string aSymbol, int anInterval) => throw new NotImplementedException();

        public override Task<bool> Convert(string aFromCurrency, string aToCurrency, decimal anAmount, Guid anActionId, bool isBuy, bool isTestMode, int aPrecision, int retryAttempt = 0) => throw new System.NotImplementedException();

        public override Task<Transfer> Transfer(Transfer aTransfer, Exchange anExchange) => throw new System.NotImplementedException();

        private static List<string> SupportedProductIds { get; } = new List<string> {"BTC_USDT"};
        public static CryptoDotCom AuthenticateNew() => new CryptoDotCom();

        public override async Task<List<Coin>> GetCoins() {
            var coins = new List<Coin>();
            foreach (var supportedProduct in SupportedProductIds) {
                var coin = new Coin();
                var name = supportedProduct.FirstStringFromSplit('_');
                coin.DisplayName = name;
                coin.Name = name;
                coin.Exchange = EXCHANGE_NAME;
                coin.Tradable = true;
                var tickerPrice = await GetTickerPrice(supportedProduct);
                coin.Price = tickerPrice.result.data.a.ToDecimal();
                coins.Add(coin);
            }
            return coins;
        }

        public override string GetDepositAddress(string aCurrencyType) => throw new System.NotImplementedException();

        private string BuildTickerPriceUrl(string aProductId) => $"{BASE_URL}/{Endpoints.PUBLIC}/{Endpoints.GET_TICKER}?{ParameterNames.INSTRUMENT_NAME}={aProductId}";

        private async Task<Ticker> GetTickerPrice(string aProductId) {
            var tickerRequest = Request.CreateRequestWithAgent(BuildTickerPriceUrl(aProductId), RequestMethods.GET);
            return await Request.Get<Ticker>(tickerRequest);
        }

        private static class Endpoints {
            public const string PUBLIC = "public";
            public const string GET_TICKER = "get-ticker";
        }

        private static class ParameterNames {
            public const string INSTRUMENT_NAME = "instrument_name";
        }
    }
}