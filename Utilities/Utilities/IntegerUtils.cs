namespace Utilities {
    public static class IntegerUtils {
        public static double ToDouble(this int anInteger) => anInteger;
        public static DateTime ToEpoch(this int anEpoch) => DateTimeOffset.FromUnixTimeSeconds(anEpoch).DateTime;
    }
}