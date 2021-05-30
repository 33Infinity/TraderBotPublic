using System.Collections.Generic;
using Trader.Models;
using Trader.Models.Liquid;
using Trader.Network.Requests;

namespace Trader.Exchanges {
    public class Liquid : Exchange {
        private const string BASE_URL = "https://api.liquid.com";
        private const string EXCHANGE_NAME = "Liquid";
        private static List<string> SupportedProductIds { get; } = new List<string> {"BTCUSD"};

        public static Liquid AuthenticateNew() => new Liquid();

        public override List<Coin> GetCoins() {
            var coins = new List<Coin>();
            var products = GetProducts();
            foreach (var supportedProduct in SupportedProductIds) {
                var product = products.Find(eachProduct => eachProduct.currency_pair_code == supportedProduct);
                if (product == null) continue;
                var name = supportedProduct.Replace("USD", "");
                var coin = new Coin {
                    DisplayName = name,
                    Name = name,
                    Exchange = EXCHANGE_NAME,
                    Tradable = true,
                    Price = product.last_traded_price
                };
                coins.Add(coin);
            }
            return coins;
        }

        private string BuildProductsUrl() => $"{BASE_URL}/{Endpoints.PRODUCTS}";

        private List<Product> GetProducts() {
            var productRequest = Request.CreateRequest(BuildProductsUrl(), RequestMethods.GET);
            return Request.Get<List<Product>>(productRequest);
        }

        private static class Endpoints {
            public const string PRODUCTS = "products";
        }
    }
}