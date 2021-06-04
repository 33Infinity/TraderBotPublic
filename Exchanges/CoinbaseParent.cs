using System.Collections.Generic;
using Trader.Models.CoinbasePro;
using Trader.Network.Requests;
using Trader.Utils;

namespace Trader.Exchanges {
    public abstract class CoinbaseParent : Exchange {
        protected static List<string> SupportedProductIds { get; } = new List<string> {"BTC-USD"};
        protected string Key { get; set; }
        protected string Secret { get; set; }

        protected static string GenerateSignature(string aTimestamp, string aMethod, string aUrl, string aBody, string aSecret = "") =>
            StringUtil.GetHmacInHex(aSecret, aTimestamp + aMethod + aUrl + aBody);

        protected Time GetTime(string aUrl) => Request.Get<Time>(Request.CreateRequest(aUrl, RequestMethods.GET));
    }
}