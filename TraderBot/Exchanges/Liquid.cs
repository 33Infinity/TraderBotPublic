using System;
using System.Collections.Generic;
using System.Net;
using System.Threading.Tasks;
using Trader.Models;
using Trader.Models.Liquid;
using Trader.Network.Requests;
using Trader.Utils;

namespace Trader.Exchanges {
    public class Liquid : Exchange {
        private const string BASE_URL = "https://api.liquid.com";
        private const string EXCHANGE_NAME = "Liquid";
        public override string Name => EXCHANGE_NAME;
        public override List<Address> Addresses { get; }

        public override Task<decimal> GetCurrentBalance(string aCurrency) => throw new System.NotImplementedException();

        public override Task<decimal> GetSymbolPrice(string aSymbol, int anInterval) => throw new NotImplementedException();

        public override Task<bool> Convert(string aFromCurrency, string aToCurrency, decimal anAmount, Guid anActionId, bool isBuy, bool isTestMode, int aPrecision, int retryAttempt = 0) => throw new System.NotImplementedException();

        public override Task<Transfer> Transfer(Transfer aTransfer, Exchange anExchange) => throw new System.NotImplementedException();

        private static List<string> SupportedProductIds { get; } = new List<string> {"BTCUSD"};

        public static Liquid AuthenticateNew() => new Liquid();

        public override async Task<List<Coin>> GetCoins() {
            var coins = new List<Coin>();
            var products = await GetProducts();
            foreach (var supportedProduct in SupportedProductIds) {
                var product = products.Find(eachProduct => eachProduct.currency_pair_code == supportedProduct);
                if (product == null) continue;
                var name = supportedProduct.Replace("USD", "");
                var coin = new Coin {
                    DisplayName = name,
                    Name = name,
                    Exchange = EXCHANGE_NAME,
                    Tradable = true,
                    Price = product.last_traded_price.ToDecimal()
                };
                coins.Add(coin);
            }
            return coins;
        }

        public override string GetDepositAddress(string aCurrencyType) => throw new System.NotImplementedException();

        private string BuildProductsUrl() => $"{BASE_URL}/{Endpoints.PRODUCTS}";

        private async Task<List<Product>> GetProducts() {
            var productRequest = Request.CreateRequestWithAgent(BuildProductsUrl(), RequestMethods.GET);
            AddAuthHeaders(productRequest);
            return await Request.Get<List<Product>>(productRequest);
        }

        private void AddAuthHeaders(WebRequest aRequest) => Request.AddHeader(aRequest, HeaderNames.VERSON, "2");

        private static class HeaderNames {
            public const string VERSON = "X-Quoine-API-Version";
        }

        private static class Endpoints {
            public const string PRODUCTS = "products";
        }
    }
}