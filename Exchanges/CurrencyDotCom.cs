using System;
using System.Collections.Generic;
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

        public override decimal GetCurrentBalance(string aCurrency) => throw new NotImplementedException();

        public override bool Convert(string aFromCurrency, string aToCurrency) => throw new NotImplementedException();

        public override bool Transfer(string aPotentialTransferToExchange, string aPotentialTransferCurrencyType, in decimal aPotentialTransferStartingAmount, Exchange anExchange) => throw new NotImplementedException();

        public static CurrencyDotCom AuthenticateNew() => new CurrencyDotCom();
        public override List<Coin> GetCoins() {
            var coins = new List<Coin>();
            var marketData = GetMarketData();
            var btcusdCoin = new Coin {
                DisplayName = "BTC",
                Name = "BTC",
                Exchange = EXCHANGE_NAME,
                Tradable = true,
                Price = marketData.data.BTCUSD.last.ToDecimal()
            };
            coins.Add(btcusdCoin);
            return coins;
        }

        public override string GetDepositAddress(string aCurrencyType) => throw new NotImplementedException();

        private string BuildMarketDataUrl => $"{BASE_URL}/{Endpoints.SUMMARY}";

        private MarketData GetMarketData() {
            var marketDataRequest = Request.CreateRequest(BuildMarketDataUrl, RequestMethods.GET);
            return Request.Get<MarketData>(marketDataRequest, "/");
        }

        private static class Endpoints {
            public const string SUMMARY = "summary";
        }
    }
}