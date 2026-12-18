namespace Trader.Replay.Numerics;

/// <summary>
/// Fixed-window maximum or minimum, one value at a time, as
/// <c>Series.rolling(n).max()</c> / <c>.min()</c>: NaN until the window holds
/// n values, and NaN while any value in it is NaN. Uses a monotonic deque, so
/// each update is O(1) amortised. Selecting an extremum involves no rounding.
/// </summary>
public sealed class RollingExtremum
{
    private readonly int _window;
    private readonly bool _isMax;
    private readonly double[] _values;   // ring of the last n values
    private readonly long[] _deque;      // ring of candidate indexes, extremum at the head
    private int _head;
    private int _count;
    private long _index;
    private long _lastNaN = long.MinValue;

    public RollingExtremum(int window, bool isMax)
    {
        if (window < 1) throw new ArgumentOutOfRangeException(nameof(window));
        _window = window;
        _isMax = isMax;
        _values = new double[window];
        _deque = new long[window];
    }

    public double Update(double value)
    {
        var i = _index++;
        _values[i % _window] = value;

        // Drop the candidate that has left the window.
        if (_count > 0 && _deque[_head] <= i - _window)
        {
            _head = (_head + 1) % _window;
            _count--;
        }

        if (double.IsNaN(value))
        {
            _lastNaN = i;
        }
        else
        {
            while (_count > 0)
            {
                var back = _values[_deque[(_head + _count - 1) % _window] % _window];
                if (_isMax ? value >= back : value <= back) _count--;
                else break;
            }
            _deque[(_head + _count) % _window] = i;
            _count++;
        }

        if (i < _window - 1 || _lastNaN > i - _window) return double.NaN;
        return _values[_deque[_head] % _window];
    }
}
