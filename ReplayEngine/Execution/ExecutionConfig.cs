namespace Trader.Replay.Execution;

/// <summary>
/// How orders are filled and positions are closed. A null (or zero, for the
/// pip distances) switches the feature off.
/// </summary>
public sealed record ExecutionConfig
{
    /// <summary>Position size in base units; P&amp;L is reported as one unit of currency per pip per 10,000 units.</summary>
    public double Units { get; init; } = 10000;

    /// <summary>Hard stop, in pips from the entry price.</summary>
    public double? StopPips { get; init; }

    /// <summary>Take-profit, in pips from the entry price.</summary>
    public double? TargetPips { get; init; }

    /// <summary>Trailing stop, in pips behind the best price reached since entry.</summary>
    public double? TrailPips { get; init; }

    /// <summary>Candles a position must be held before a signal may close it. Stops and targets ignore this.</summary>
    public int MinHold { get; init; }

    /// <summary>Candles to wait after a close before a new entry.</summary>
    public int Cooldown { get; init; }

    /// <summary>Skip an entry when the candle's bid/ask spread exceeds this many pips.</summary>
    public double? MaxSpreadPips { get; init; }

    /// <summary>
    /// Fill at mid +/- half of this spread instead of at the recorded bid/ask.
    /// The recorded spread still drives <see cref="MaxSpreadPips"/>.
    /// </summary>
    public double? AssumedSpreadPips { get; init; }

    /// <summary>
    /// Close positions and cancel pending entries on the last candle before a
    /// gap in the data longer than this many hours (a weekend).
    /// </summary>
    public double? FlatGapHours { get; init; }

    /// <summary>Close whatever is open on the last candle of the run.</summary>
    public bool FlattenAtEnd { get; init; } = true;

    public bool HasStop => StopPips is > 0 or < 0;
    public bool HasTarget => TargetPips is > 0 or < 0;
    public bool HasTrail => TrailPips is > 0 or < 0;
    public bool HasGapRule => FlatGapHours is > 0 or < 0;
}
