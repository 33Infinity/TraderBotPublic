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

    /// <summary>Hard stop as a multiple of the ATR at the candle the entry was decided on. Replaces <see cref="StopPips"/>.</summary>
    public double? StopAtr { get; init; }

    /// <summary>Take-profit as a multiple of that ATR. Replaces <see cref="TargetPips"/>.</summary>
    public double? TargetAtr { get; init; }

    /// <summary>Trailing distance as a multiple of that ATR. Replaces <see cref="TrailPips"/>.</summary>
    public double? TrailAtr { get; init; }

    /// <summary>ATR length in candles for the three multiples above.</summary>
    public int AtrPeriod { get; init; } = 14;

    /// <summary>Size each trade so that its stop distance loses this much. Needs a stop.</summary>
    public double? RiskPerTrade { get; init; }

    /// <summary>A candle that opens beyond a stop or target fills at the open instead of at the level.</summary>
    public bool GapFills { get; init; }

    /// <summary>
    /// Test stops, targets and trails against the side a close trades on (bid
    /// for longs, ask for shorts), half the candle's closing spread away from
    /// the recorded mid prices.
    /// </summary>
    public bool QuoteSideExits { get; init; }

    /// <summary>Do not open a position on the last candle before a <see cref="FlatGapHours"/> gap.</summary>
    public bool NoEntryBeforeGap { get; init; }

    /// <summary>Only enter on candles opening in [start, end) hours UTC; start &gt; end wraps past midnight.</summary>
    public (int Start, int End)? EntryHours { get; init; }

    public bool HasStopAtr => StopAtr is > 0 or < 0;
    public bool HasTargetAtr => TargetAtr is > 0 or < 0;
    public bool HasTrailAtr => TrailAtr is > 0 or < 0;
    public bool UsesAtr => HasStopAtr || HasTargetAtr || HasTrailAtr;
    public bool HasRiskSizing => RiskPerTrade is > 0 or < 0;

    public bool HasStop => HasStopAtr || StopPips is > 0 or < 0;
    public bool HasTarget => HasTargetAtr || TargetPips is > 0 or < 0;
    public bool HasTrail => HasTrailAtr || TrailPips is > 0 or < 0;
    public bool HasGapRule => FlatGapHours is > 0 or < 0;
}
