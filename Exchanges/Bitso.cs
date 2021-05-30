using System.Collections.Generic;
using System.Linq;
using Trader.Models;
using Trader.Models.Bitso;
using Trader.Network.Requests;
using Trader.Utils;

namespace Trader.Exchanges {
    public class Bitso : Exchange {
        private const string BASE_URL = "https://api.bitso.com/v3";
        private const string EXCHANGE_NAME = "Bitso";
        private static List<string> SupportedProductIds { get; } = new List<string> {"btc_usd"};

        public static Bitso AuthenticateNew() => new Bitso();

        public override List<Coin> GetCoins() {
            var coins = new List<Coin>();
            foreach (var supportedProduct in SupportedProductIds) {
                var name = supportedProduct.FirstStringFromSplit('_').ToUpper();
                var ticker = GetTicker(supportedProduct);
                if (ticker == null) continue;
                var coin = new Coin {
                    DisplayName = name,
                    Name = name,
                    Exchange = EXCHANGE_NAME,
                    Tradable = true,
                    Price = ticker.payload.last
                };
                coins.Add(coin);
            }
            return coins;
        }

        private string BuildTickerUrl(string aProductId) => $"{BASE_URL}/{Endpoints.TICKER}?{ParameterNames.BOOK}={aProductId}";

        private Ticker GetTicker(string aProductId) {
            var tickerRequest = Request.CreateRequest(BuildTickerUrl(aProductId), RequestMethods.GET);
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