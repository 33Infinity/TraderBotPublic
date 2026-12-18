namespace Trader.Replay.Data;

/// <summary>
/// One pair's candles in time order, stored by column. Times are whole seconds
/// since 1970-01-01 in the data's own (zone-less) clock.
/// </summary>
public sealed class Bars
{
    public Bars(long[] time, double[] open, double[] high, double[] low, double[] close,
        double[] volume, double[] bid, double[] ask)
    {
        Time = time; Open = open; High = high; Low = low; Close = close;
        Volume = volume; Bid = bid; Ask = ask;
    }

    public long[] Time { get; }
    public double[] Open { get; }
    public double[] High { get; }
    public double[] Low { get; }
    public double[] Close { get; }
    public double[] Volume { get; }
    public double[] Bid { get; }
    public double[] Ask { get; }

    public int Count => Time.Length;

    /// <summary>The same candles ordered by open time; ties keep their current order.</summary>
    public Bars SortedByTime()
    {
        var n = Count;
        var sorted = true;
        for (var i = 1; i < n && sorted; i++) sorted = Time[i] >= Time[i - 1];
        if (sorted) return this;

        var order = new int[n];
        for (var i = 0; i < n; i++) order[i] = i;
        var time = Time;
        Array.Sort(order, (a, b) =>
        {
            var c = time[a].CompareTo(time[b]);
            return c != 0 ? c : a.CompareTo(b);
        });
        T[] Take<T>(T[] source)
        {
            var result = new T[n];
            for (var i = 0; i < n; i++) result[i] = source[order[i]];
            return result;
        }
        return new Bars(Take(Time), Take(Open), Take(High), Take(Low), Take(Close),
            Take(Volume), Take(Bid), Take(Ask));
    }

    /// <summary>Concatenate runs of candles.</summary>
    public static Bars Concat(IReadOnlyList<Bars> parts)
    {
        var n = parts.Sum(p => p.Count);
        var result = new Bars(new long[n], new double[n], new double[n], new double[n], new double[n],
            new double[n], new double[n], new double[n]);
        var at = 0;
        foreach (var p in parts)
        {
            Array.Copy(p.Time, 0, result.Time, at, p.Count);
            Array.Copy(p.Open, 0, result.Open, at, p.Count);
            Array.Copy(p.High, 0, result.High, at, p.Count);
            Array.Copy(p.Low, 0, result.Low, at, p.Count);
            Array.Copy(p.Close, 0, result.Close, at, p.Count);
            Array.Copy(p.Volume, 0, result.Volume, at, p.Count);
            Array.Copy(p.Bid, 0, result.Bid, at, p.Count);
            Array.Copy(p.Ask, 0, result.Ask, at, p.Count);
            at += p.Count;
        }
        return result;
    }
}
