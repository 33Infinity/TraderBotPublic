using System.Collections.Generic;
using System.Threading.Tasks;
using Trader.Models.CoinbasePro.Public;
using Trader.Network.Requests;
using Trader.Utils;

namespace Trader.Exchanges {
    public abstract class CoinbaseParent : Exchange {
        protected static List<string> SupportedProductIds { get; } = new List<string> {"BTC-USDT"};
        protected string Key { get; set; }
        protected string Secret { get; set; }

        protected static string GenerateSignature(string aTimestamp, string aMethod, string aUrl, string aBody, string aSecret = "") =>
            StringUtil.GetHmacInHex(aSecret, aTimestamp + aMethod + aUrl + aBody);

        protected async Task<Time> GetTime(string aUrl) => await Request.Get<Time>(Request.CreateRequestWithAgent(aUrl, RequestMethods.GET));

        protected static class HeaderNames {
            public const string CB_ACCESS_KEY = "CB-ACCESS-KEY";
            public const string CB_ACCESS_SIGN = "CB-ACCESS-SIGN";
            public const string CB_ACCESS_TIMESTAMP = "CB-ACCESS-TIMESTAMP";
            public const string CB_ACCESS_PASSPHRASE = "CB-ACCESS-PASSPHRASE";
        }

        public override Task<decimal> GetSymbolPrice(string aSymbol, int anInterval) => throw new System.NotImplementedException();
    }
}