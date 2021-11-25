namespace Utilities {
    public static class StringUtils {
        public static string RemoveLastX(this string aStr, int anAmountToRemove) {
            if (aStr.Length == 0) return "";
            return aStr.Remove(aStr.Length - 1, anAmountToRemove);
        }
    }
}