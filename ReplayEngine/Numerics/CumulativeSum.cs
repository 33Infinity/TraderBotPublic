namespace Trader.Replay.Numerics;

/// <summary>
/// Running sum as <c>Series.cumsum()</c>: plain left-to-right addition, where a
/// NaN input contributes zero to the sum and yields NaN for that position only.
/// </summary>
public struct CumulativeSum
{
    private double _sum;
    private bool _started;

    public double Update(double value)
    {
        var missing = double.IsNaN(value);
        var term = missing ? 0.0 : value;
        if (_started) _sum += term;
        else { _sum = term; _started = true; }
        return missing ? double.NaN : _sum;
    }
}
