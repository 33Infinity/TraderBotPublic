namespace Trader.Replay.Numerics;

/// <summary>
/// Fixed-window sample variance (ddof = 1), one value at a time. Bit-identical
/// to <c>Series.rolling(n).var()</c> in pandas 3.1: Welford's online update with
/// Kahan compensation, removing the leaving value before adding the entering
/// one, and recomputing the whole window from scratch whenever an update loses
/// more than about three decimal digits to cancellation.
/// </summary>
public sealed class RollingVariance
{
    /// <summary>machine epsilon * 1e3, as pandas computes it.</summary>
    private const double InverseConditionTolerance = 2.220446049250313e-16 * 1e3;

    private readonly int _window;
    private readonly double[] _ring;
    private long _index;
    private double _observations;
    private double _mean;
    private double _sumSquaredDeviations;
    private double _compensationAdd;
    private double _compensationRemove;
    private bool _unstable;

    public RollingVariance(int window)
    {
        if (window < 1) throw new ArgumentOutOfRangeException(nameof(window));
        _window = window;
        _ring = new double[window];
    }

    /// <summary>How many times the window was recomputed after suspected cancellation.</summary>
    public long Recomputations { get; private set; }

    public double Update(double value)
    {
        var requiresRecompute = _index == 0 || _window == 1;
        var leaving = _ring[_index % _window];
        _ring[_index % _window] = value;

        if (!requiresRecompute)
        {
            if (_index >= _window) Remove(leaving);
            Add(value);
        }

        if (requiresRecompute || _unstable)
        {
            if (!requiresRecompute) Recomputations++;
            _mean = _sumSquaredDeviations = _observations = 0.0;
            _compensationAdd = _compensationRemove = 0.0;
            var first = Math.Max(0, _index - _window + 1);
            for (var j = first; j <= _index; j++) Add(_ring[j % _window]);
            _unstable = false;
        }
        _index++;

        if (_observations >= _window && _observations > 1.0)
            return _sumSquaredDeviations / (_observations - 1.0);
        return double.NaN;
    }

    /// <summary><c>rolling(n).std()</c>: the square root, with a negative variance clamped to zero.</summary>
    public double UpdateStd(double value)
    {
        var variance = Update(value);
        if (double.IsNaN(variance)) return double.NaN;
        return variance < 0 ? 0.0 : Math.Sqrt(variance);
    }

    private void Add(double value)
    {
        var previousM2 = _sumSquaredDeviations;
        if (double.IsNaN(value)) return;
        _observations += 1.0;
        var previousMean = _mean - _compensationAdd;
        var y = value - _compensationAdd;
        var t = y - _mean;
        _compensationAdd = t + _mean - y;
        _mean = _observations != 0.0 ? _mean + t / _observations : 0.0;
        _sumSquaredDeviations += (value - previousMean) * (value - _mean);
        if (previousM2 * InverseConditionTolerance > _sumSquaredDeviations) _unstable = true;
    }

    private void Remove(double value)
    {
        var previousM2 = _sumSquaredDeviations;
        if (double.IsNaN(value)) return;
        _observations -= 1.0;
        if (_observations != 0.0)
        {
            var previousMean = _mean - _compensationRemove;
            var y = value - _compensationRemove;
            var t = y - _mean;
            _compensationRemove = t + _mean - y;
            _mean -= t / _observations;
            _sumSquaredDeviations -= (value - previousMean) * (value - _mean);
            if (previousM2 * InverseConditionTolerance > _sumSquaredDeviations) _unstable = true;
        }
        else
        {
            _mean = 0.0;
            _sumSquaredDeviations = 0.0;
            _unstable = false;
        }
    }
}
