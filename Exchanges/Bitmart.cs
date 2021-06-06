using System;
using System.Collections.Generic;
using System.Linq;
using Trader.Models;
using Trader.Models.Bitmart;
using Trader.Models.Bitmart.Public;
using Trader.Network.Requests;
using Trader.Storage;
using Trader.Utils;

namespace Trader.Exchanges {
    public class Bitmart : Exchange {
        private const string BASE_URL = "https://api-cloud.bitmart.com";
        private const string EXCHANGE_NAME = "Bitmart";
        private static List<string> SupportedProductIds { get; } = new List<string> {"BTC_USDT"};
        private string Key { get; }
        private string Secret { get; }
        private string Memo { get; }

        public override string Name => EXCHANGE_NAME;

        private Bitmart(string aKey, string aSecret, string aMemo) {
            Key = aKey;
            Secret = aSecret;
            Memo = aMemo;
        }

        public static Bitmart AuthenticateNew() {
            var auth = SqlHelper.Select<BitmartAuth>().FirstOrDefault();
            if (auth != null) return new Bitmart(auth.Key, auth.Secret, auth.Memo);
            var newAuth = new BitmartAuth();
            Console.WriteLine("Enter Bitmart Key");
            newAuth.Key = Console.ReadLine();
            Console.WriteLine("Enter Bitmart Secret");
            newAuth.Secret = Console.ReadLine();
            Console.WriteLine("Enter Bitmart Memo");
            newAuth.Memo = Console.ReadLine();
            SqlHelper.Insert(newAuth);
            return new Bitmart(newAuth.Key, newAuth.Secret, newAuth.Memo);
        }

        public override List<Coin> GetCoins() {
            var coins = new List<Coin>();
            foreach (var supportedProduct in SupportedProductIds) {
                var coin = new Coin {
                    DisplayName = supportedProduct,
                    Name = supportedProduct,
                    Exchange = EXCHANGE_NAME,
                    Tradable = true
                };
                var ticker = GetTicker(supportedProduct);
                coin.Price = ticker.data.tickers.First().last_price.ToDecimal();
                coins.Add(coin);
            }
            return coins;
        }

        private string BuildTickerUrl(string aProductId) => $"{BASE_URL}/{Endpoints.SPOT}/{Endpoints.V1}/{Endpoints.TICKER}?{ParameterNames.SYMBOL}={aProductId}";

        private Currency GetTicker(string aProductId) {
            var tickerRequest = Request.CreateRequest(BuildTickerUrl(aProductId), RequestMethods.GET);
            return Request.Get<Currency>(tickerRequest);
        }

        public override string GetDepositAddress() => throw new NotImplementedException();

        public override decimal GetCurrentBalance(string aCurrency) => throw new NotImplementedException();

        public override bool Convert(string aFromCurrency, string aToCurrency) => throw new NotImplementedException();

        public override bool Transfer(string aPotentialTransferToExchange, string aPotentialTransferCurrencyType, in decimal aPotentialTransferStartingAmount) => throw new NotImplementedException();

        private static class HeaderNames {
            public const string X_BM_KEY = "X-BM-KEY";
            public const string X_BM_SIGN = "X-BM-SIGN";
            public const string X_BM_TIMESTAMP = "X-BM-TIMESTAMP";
        }

        private static class Endpoints {
            public const string SPOT = "spot";
            public const string V1 = "v1";
            public const string TICKER = "ticker";
        }

        private static class ParameterNames {
            public const string SYMBOL = "symbol";
        }
    }
}