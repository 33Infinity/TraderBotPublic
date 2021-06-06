using System.Collections.Generic;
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

        public override decimal GetCurrentBalance(string aCurrency) => throw new System.NotImplementedException();

        public override bool Convert(string aFromCurrency, string aToCurrency) => throw new System.NotImplementedException();

        public override bool Transfer(string aPotentialTransferToExchange, string aPotentialTransferCurrencyType, in decimal aPotentialTransferStartingAmount, Exchange anExchange) => throw new System.NotImplementedException();

        private static List<string> SupportedProductIds { get; } = new List<string> {"BTCUSD"};
        public static Exrates AuthenticateNew() => new Exrates();
        public override List<Coin> GetCoins() {
            var coins = new List<Coin>();
            foreach (var supportedProduct in SupportedProductIds) {
                var name = supportedProduct.Replace("USD", "");
                var coin = new Coin();
                coin.DisplayName = name;
                coin.Name = name;
                coin.Exchange = EXCHANGE_NAME;
                coin.Tradable = true;
                var ticker = GetTicker(supportedProduct);
                coin.Price = ticker.data.last.ToDecimal();
                coins.Add(coin);
            }
            return coins;
        }

        public override string GetDepositAddress(string aCurrencyType) => throw new System.NotImplementedException();

        private string BuildTickerUrl(string aProductId) => $"{BASE_URL}/{Endpoints.TICKER}?{Endpoints.PAIR}={aProductId}";

        private Ticker GetTicker(string aProductId) {
            var tickerRequest = Request.CreateRequest(BuildTickerUrl(aProductId), RequestMethods.GET);
            return Request.Get<Ticker>(tickerRequest);
        }

        private static class Endpoints {
            public const string TICKER = "ticker";
            public const string PAIR = "pair";
        }
    }
}