namespace Trader.Replay.Numerics;

/// <summary>
/// Exponentially weighted mean, one value at a time. Bit-identical to
/// <c>Series.ewm(..., adjust=False).mean()</c> (ignore_na=False, min_periods=0).
///
/// The recurrence is written out exactly as pandas evaluates it: two products
/// and a sum, never a fused multiply-add (fusing changes the last bit of most
/// values), a division by <c>(1 - alpha) + alpha</c> rather than an assumed 1,
/// and no update at all when the new value equals the running mean.
/// </summary>
public struct Ewm
{
    private readonly double _oldWeightFactor;
    private readonly double _newWeight;
    private double _weighted;
    private double _oldWeight;
    private bool _started;

    private Ewm(double centerOfMass)
    {
        var alpha = 1.0 / (1.0 + centerOfMass);
        _oldWeightFactor = 1.0 - alpha;
        _newWeight = alpha;
        _weighted = double.NaN;
        _oldWeight = 1.0;
        _started = false;
    }

    /// <summary><c>ewm(span=n)</c>: centre of mass (n - 1) / 2.</summary>
    public static Ewm FromSpan(int span) => new((span - 1) / 2.0);

    /// <summary><c>ewm(alpha=1/n)</c>: centre of mass (1 - a) / a with a = 1/n, as pandas derives it.</summary>
    public static Ewm FromReciprocalAlpha(int n)
    {
        var alpha = 1.0 / n;
        return new Ewm((1.0 - alpha) / alpha);
    }

    public double Update(double current)
    {
        if (!_started)
        {
            _started = true;
            _weighted = current;
            _oldWeight = 1.0;
            return _weighted;
        }

        var isObservation = !double.IsNaN(current);
        if (!double.IsNaN(_weighted))
        {
            // A missing value still decays the weight of the history.
            _oldWeight *= _oldWeightFactor;
            if (isObservation)
            {
                if (_weighted != current)
                {
                    _weighted = _oldWeight * _weighted + _newWeight * current;
                    _weighted /= _oldWeight + _newWeight;
                }
                _oldWeight = 1.0;
            }
        }
        else if (isObservation)
        {
            _weighted = current;
        }
        return _weighted;
    }
}
