using Newtonsoft.Json;
using System.Text.Json.Serialization;

namespace Utilities {
    public static class StringUtils {
        public static string RemoveLastX(this string aStr, int anAmountToRemove) {
            if (aStr.Length == 0) return "";
            return aStr.Remove(aStr.Length - 1, anAmountToRemove);
        }

        public static DateTime ToDatetime(this string aStr) {
            if (string.IsNullOrEmpty(aStr)) return DateTime.MinValue;
            try {
                return Convert.ToDateTime(aStr);
            } catch {
                return DateTime.MinValue;
            }
        }
        public static int ToInteger(this string aStr) => int.Parse(aStr); 

        public static Double ToDouble(this string aStr) {
            if (aStr == null) return Double.MinValue;
            try {
                return Convert.ToDouble(aStr);
            }
            catch {
                return Double.MinValue;
            }
        }

        public static string ValueOrDefault(this string aStr, string aDefaultValue = "") {
            if (aStr == null || aStr.Length == 0) return aDefaultValue;
            return aStr;
        }

        public static T DeserializeObjectFromString<T>(this string aString) => JsonConvert.DeserializeObject<T>(aString);
    }
}