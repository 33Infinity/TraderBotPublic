namespace Trader.Utils {
    public static class StringUtil {
        public static string FirstStringFromSplit(this string aString, char aDelimiter) {
            if (string.IsNullOrEmpty(aString)) return "";
            return aString.Split(aDelimiter)[0];
        }
    }
}