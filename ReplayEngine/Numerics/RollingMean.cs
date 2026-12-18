namespace Trader.Replay.Numerics;

/// <summary>
/// Fixed-window mean, one value at a time. Bit-identical to
/// <c>Series.rolling(n).mean()</c>: a running sum maintained by Kahan-compensated
/// removal of the value leaving the window, then compensated addition of the
/// value entering it, with separate compensation terms for each.
/// </summary>
public sealed class RollingMean
{
    private readonly int _window;
    private readonly double[] _ring;
    private long _index;
    private long _observations;
    private long _negatives;
    private double _sum;
    private double _compensationAdd;
    private double _compensationRemove;
    private long _consecutiveSame;
    private double _previous;

    public RollingMean(int window)
    {
        if (window < 1) throw new ArgumentOutOfRangeException(nameof(window));
        _window = window;
        _ring = new double[window];
    }

    public double Update(double value)
    {
        if (_index == 0 || _window == 1)
        {
            _compensationAdd = _compensationRemove = _sum = 0.0;
            _observations = _negatives = 0;
            _previous = value;
            _consecutiveSame = 0;
            Add(value);
        }
        else
        {
            if (_index >= _window) Remove(_ring[_index % _window]);
            Add(value);
        }
        _ring[_index % _window] = value;
        _index++;

        if (_observations < _window) return double.NaN;
        var result = _sum / _observations;
        if (_consecutiveSame >= _observations) return _previous;
        if (_negatives == 0 && result < 0) return 0.0;
        if (_negatives == _observations && result > 0) return 0.0;
        return result;
    }

    private void Add(double value)
    {
        if (double.IsNaN(value)) return;
        _observations++;
        var y = value - _compensationAdd;
        var t = _sum + y;
        _compensationAdd = t - _sum - y;
        _sum = t;
        if (double.IsNegative(value)) _negatives++;
        _consecutiveSame = value == _previous ? _consecutiveSame + 1 : 1;
        _previous = value;
    }

    private void Remove(double value)
    {
        if (double.IsNaN(value)) return;
        _observations--;
        var y = -value - _compensationRemove;
        var t = _sum + y;
        _compensationRemove = t - _sum - y;
        _sum = t;
        if (double.IsNegative(value)) _negatives--;
    }
}
