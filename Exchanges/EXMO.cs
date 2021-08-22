using System;
using System.Collections.Generic;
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

        public override decimal GetCurrentBalance(string aCurrency) => throw new System.NotImplementedException();

        public override bool Convert(string aFromCurrency, string aToCurrency, decimal anAmount, Guid anActionId, bool isBuy) => throw new System.NotImplementedException();

        public override Transfer Transfer(Transfer aTransfer, Exchange anExchange) => throw new System.NotImplementedException();

        public static EXMO AuthenticateNew() => new EXMO();
        public override List<Coin> GetCoins() {
            var coins = new List<Coin>();
            var coin = new Coin();
            coin.DisplayName = "BTC";
            coin.Name = "BTC";
            coin.Exchange = EXCHANGE_NAME;
            coin.Tradable = true;
            var ticker = GetTicker();
            coin.Price = ticker.BTC_USD.last_trade.ToDecimal();
            coins.Add(coin);
            return coins;
        }

        public override string GetDepositAddress(string aCurrencyType) => throw new System.NotImplementedException();

        private string BuildTickerUrl() => $"{BASE_URL}/{Endpoints.TICKER}";

        private Ticker GetTicker() {
            var tickerRequest = Request.CreateRequestWithAgent(BuildTickerUrl(), RequestMethods.GET);
            return Request.Get<Ticker>(tickerRequest);
        }

        private static class Endpoints {
            public const string TICKER = "ticker";
        }
    }
}