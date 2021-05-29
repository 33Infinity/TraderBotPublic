using System;
using System.Collections.Generic;
using System.Linq;
using Trader.Models;
using Trader.Models.Coinbase;
using Trader.Network.Requests;
using Trader.Storage;

namespace Trader.Exchanges {
    public sealed class Coinbase : CoinbaseParent {
        private const string BASE_URL = "https://api.coinbase.com/v2";
        private const string EXCHANGE_NAME = "Coinbase";

        private Coinbase(string aKey) => Key = aKey;

        public static Coinbase AuthenticateNew() {
            var auth = SqlHelper.Select<CoinbaseAuth>().FirstOrDefault();
            if (auth != null) return new Coinbase(auth.Key);
            var newAuth = new CoinbaseAuth();
            Console.WriteLine("Enter Coinbase Key");
            newAuth.Key = Console.ReadLine();
            SqlHelper.Insert(newAuth);
            return new Coinbase(newAuth.Key);
        }

        public override List<Coin> GetCoins() {
            var coins = new List<Coin>();
            foreach (var supportedProduct in SupportedProductIds) {
                var coin = new Coin();
                var name = GetDisplayNameFromSupportedProductType(supportedProduct);
                coin.DisplayName = name;
                coin.Name = name;
                coin.Exchange = EXCHANGE_NAME;
                coin.Tradable = true;
                var spotPrice = GetSpotPrice(supportedProduct);
                coin.Price = spotPrice.data.amount;
                coins.Add(coin);
            }
            return coins;
        }

        private string GetDisplayNameFromSupportedProductType(string aSupportedType) => aSupportedType.Split('-')[0];

        private string BuildSpotPriceUrl(string aProductId) => $"{BASE_URL}/{Endpoints.PRICES}/{aProductId}/{Endpoints.SPOT}";

        private SpotPrice GetSpotPrice(string aProductId) {
            var spotPriceRequest = Request.CreateRequest(BuildSpotPriceUrl(aProductId), RequestMethods.GET);
            return Request.Get<SpotPrice>(spotPriceRequest);
        }

        private static class Endpoints {
            public const string TIME = "time";
            public const string PRICES = "prices";
            public const string SPOT = "spot";
        }
    }
}