namespace Utilities {
    public static class DateTimeUtils {
        public static DateTime RoundUpToNearestXMinutes(this DateTime aDateTime, TimeSpan aTimespan) => new DateTime((aDateTime.Ticks + aTimespan.Ticks - 1) / aTimespan.Ticks * aTimespan.Ticks, aDateTime.Kind);
        public static int ToEpoch(this DateTime aDateTime) => (int)((DateTimeOffset)aDateTime).ToUnixTimeSeconds();
    }
}
