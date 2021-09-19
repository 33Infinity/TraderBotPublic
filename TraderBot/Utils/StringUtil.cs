using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace Trader.Utils {
    public static class StringUtil {
        public static string FirstStringFromSplit(this string aString, char aDelimiter) {
            if (string.IsNullOrEmpty(aString)) return "";
            return aString.Split(aDelimiter)[0];
        }

        public static decimal ToDecimal(this string aString) => decimal.TryParse(aString, out _) ? decimal.Parse(aString) : 0;
        public static double ToDouble(this string aString) => double.TryParse(aString, out _) ? double.Parse(aString) : 0;

        public static string GetHmacInHex(string aKey, string aStringOfData) {
            var hmacKey = Encoding.UTF8.GetBytes(aKey);
            var dataBytes = Encoding.UTF8.GetBytes(aStringOfData);
            using var hmac = new HMACSHA256(hmacKey);
            var sig = hmac.ComputeHash(dataBytes);
            return ByteToHexString(sig);
        }

        private static string ByteToHexString(IReadOnlyList<byte> someBytes) {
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