using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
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
        private static List<string> SupportedProductIds { get; } = new List<string> {"BTC_USDC"};
        public override List<Address> Addresses { get; }
        private string Key { get; }
        private string Secret { get; }
        private string Memo { get; }

        public override string Name => EXCHANGE_NAME;

        private Bitmart(string aKey, string aSecret, string aMemo, List<Address> someAddresses) {
            Key = aKey;
            Secret = aSecret;
            Memo = aMemo;
            Addresses = someAddresses;
        }

        public static Bitmart AuthenticateNew() {
            var auth = SqlHelper.Select<BitmartAuth>().FirstOrDefault();
            if (auth != null) return new Bitmart(auth.Key, auth.Secret, auth.Memo, PopulateAddresses(auth));
            var newAuth = new BitmartAuth();
            Console.WriteLine("Enter Bitmart Key");
            newAuth.Key = Console.ReadLine();
            Console.WriteLine("Enter Bitmart Secret");
            newAuth.Secret = Console.ReadLine();
            Console.WriteLine("Enter Bitmart Memo");
            newAuth.Memo = Console.ReadLine();
            Console.WriteLine("Enter Coinbase Pro USDC Address");
            newAuth.USDCAddress = Console.ReadLine();
            Console.WriteLine("Enter Coinbase Pro BTC Address");
            newAuth.BTCAddress = Console.ReadLine();
            SqlHelper.Insert(newAuth);
            return new Bitmart(newAuth.Key, newAuth.Secret, newAuth.Memo, PopulateAddresses(newAuth));
        }

        private static List<Address> PopulateAddresses(BitmartAuth anAuthModel) => new List<Address> {Address.New("USDC", anAuthModel.USDCAddress), Address.New("BTC", anAuthModel.BTCAddress)};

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

        private string GenerateSignature(string aTimestamp, string aUrl, string aBody) =>
            StringUtil.GetHmacInHex(Secret, $"{aTimestamp}#{Memo}#{aUrl}");

        private string BuildTickerUrl(string aProductId) => $"{BASE_URL}/{Endpoints.SPOT}/{Endpoints.V1}/{Endpoints.TICKER}?{ParameterNames.SYMBOL}={aProductId}";

        private Currency GetTicker(string aProductId) {
            var tickerRequest = Request.CreateRequest(BuildTickerUrl(aProductId), RequestMethods.GET);
            return Request.Get<Currency>(tickerRequest);
        }

        public override decimal GetCurrentBalance(string aCurrency) => throw new NotImplementedException();

        public override bool Convert(string aFromCurrency, string aToCurrency) => throw new NotImplementedException();

        public override bool Transfer(string aPotentialTransferToExchange, string aPotentialTransferCurrencyType, in decimal aPotentialTransferStartingAmount, Exchange anExchange) => throw new NotImplementedException();

        private void AddAuthHeaders(WebRequest aRequest, string aPartialUrl, string aBody = "") {
            var time = DateTimeOffset.Now.ToUnixTimeSeconds().ToString();
            Console.WriteLine(time);
            var test = GenerateSignature(time, aPartialUrl, aBody);
            Console.WriteLine(test);
            Request.AddHeader(aRequest, HeaderNames.X_BM_KEY, Key);
            Request.AddHeader(aRequest, HeaderNames.X_BM_TIMESTAMP, time);
            Request.AddHeader(aRequest, HeaderNames.X_BM_SIGN, GenerateSignature(time, aPartialUrl, aBody));
        }

        private static class HeaderNames {
            public const string X_BM_KEY = "X-BM-KEY";
            public const string X_BM_SIGN = "X-BM-SIGN";
            public const string X_BM_TIMESTAMP = "X-BM-TIMESTAMP";
        }

        private static class Endpoints {
            public const string ACCOUNT = "account";
            public const string ADDRESS = "address";
            public const string DEPOSIT = "deposit";
            public const string SPOT = "spot";
            public const string TICKER = "ticker";
            public const string V1 = "v1";
        }

        private static class ParameterNames {
            public const string CURENCY = "currency";
            public const string SYMBOL = "symbol";
        }
    }
}