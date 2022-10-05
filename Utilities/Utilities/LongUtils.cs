namespace Utilities {
    public static class LongUtils { 
        public static DateTime ToEpoch(this long anEpoch) => DateTimeOffset.FromUnixTimeMilliseconds(anEpoch).DateTime;
    }
}