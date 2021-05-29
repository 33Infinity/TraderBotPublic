using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using Trader.Models;

namespace Trader.Exchanges {
    public abstract class CoinbaseParent : Exchange {
        protected static List<string> SupportedProductIds { get; } = new List<string> {"BTC-USD"};
        protected string Key { get; set; }

        public override List<Coin> GetCoins() => null;

        protected static string GenerateSignature(string aTimestamp, string aMethod, string aUrl, string aBody, string aSecret) =>
            GetHmacInHex(aSecret, aTimestamp + aMethod + aUrl + aBody);

        protected static string GetHmacInHex(string aKey, string aStringOfData) {
            var hmacKey = Encoding.UTF8.GetBytes(aKey);
            var dataBytes = Encoding.UTF8.GetBytes(aStringOfData);
            using var hmac = new HMACSHA256(hmacKey);
            var sig = hmac.ComputeHash(dataBytes);
            return ByteToHexString(sig);
        }

        protected static string ByteToHexString(IReadOnlyList<byte> someBytes) {
            var c = new char[someBytes.Count * 2];
            for (var i = 0; i < someBytes.Count; i++) {
                var b = someBytes[i] >> 4;
                c[i * 2] = (char) (87 + b + (((b - 10) >> 31) & -39));
                b = someBytes[i] & 0xF;
                c[i * 2 + 1] = (char) (87 + b + (((b - 10) >> 31) & -39));
            }
            return new string(c);
        }
    }
}