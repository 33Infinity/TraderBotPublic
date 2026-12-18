namespace Trader.Replay.Data;

/// <summary>
/// Aggregates candles into n-minute candles the way
/// <c>resample(f"{n}min")</c> does: bins are left-closed, labelled by their
/// start, and aligned to midnight of the day the series starts on. Open is the
/// first open, high and low the extremes, close and bid/ask the last values,
/// volume the sum. Bins without candles are dropped.
/// </summary>
public static class Resampler
{
    public static Bars Resample(Bars source, int minutes)
    {
        if (minutes < 1) throw new ArgumentOutOfRangeException(nameof(minutes));
        if (minutes == 1 || source.Count == 0) return source;

        var width = minutes * 60L;
        var origin = Timestamp.FloorDiv(source.Time[0], Timestamp.SecondsPerDay) * Timestamp.SecondsPerDay;

        var n = source.Count;
        var bins = 1;
        for (var i = 1; i < n; i++)
            if ((source.Time[i] - origin) / width != (source.Time[i - 1] - origin) / width) bins++;

        var result = new Bars(new long[bins], new double[bins], new double[bins], new double[bins],
            new double[bins], new double[bins], new double[bins], new double[bins]);

        var at = -1;
        var current = long.MinValue;
        double volume = 0, compensation = 0;
        for (var i = 0; i < n; i++)
        {
            var bin = (source.Time[i] - origin) / width;
            if (bin != current)
            {
                if (at >= 0) result.Volume[at] = volume;
                at++;
                current = bin;
                result.Time[at] = origin + bin * width;
                result.Open[at] = source.Open[i];
                result.High[at] = source.High[i];
                result.Low[at] = source.Low[i];
                volume = 0;
                compensation = 0;
            }
            else
            {
                if (source.High[i] > result.High[at]) result.High[at] = source.High[i];
                if (source.Low[i] < result.Low[at]) result.Low[at] = source.Low[i];
            }
            result.Close[at] = source.Close[i];
            result.Bid[at] = source.Bid[i];
            result.Ask[at] = source.Ask[i];

            // Compensated summation, as the group sum is computed.
            var y = source.Volume[i] - compensation;
            var t = volume + y;
            compensation = t - volume - y;
            volume = t;
        }
        result.Volume[at] = volume;
        return result;
    }
}
