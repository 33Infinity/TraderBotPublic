namespace Utilities {
    public static class IntegerUtils {
        public static double ToDouble(this int anInteger) => anInteger;
        public static DateTime ToEpoch(this int anEpoch) => DateTimeOffset.FromUnixTimeSeconds(anEpoch).DateTime;

        public static bool Between(this int anInteger, int aLowerBound, int aUpperBound) {
            if(anInteger < aLowerBound) return false;
            if(anInteger > aUpperBound) return false;
            return true;
        }
    }
}