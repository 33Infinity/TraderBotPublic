namespace Trader.Replay.Execution;

/// <summary>
/// Turns one strategy's desired position into trades on one pair, one candle
/// at a time. A candle only says where price started, ended and how far it
/// ranged, not the path in between, so every question about what happened
/// inside it has to be answered by rule. The rules, in the order they are
/// applied to each candle:
///
/// 1. Risk exits on an open position. With gap fills on, the candle's open is
///    tested first against the levels left by the earlier candles: a candle
///    that opens beyond the stop or the target fills at the open (a stop
///    slips, a target improves). Then the best price since entry is
///    advanced to this candle's favourable extreme, then the candle's adverse
///    extreme is tested against the stop. That assumes the favourable extreme
///    came first, which is the worse case for the position: the trailing stop
///    is as tight as this candle can make it before it is tested.
///    The stop in force is the tighter of the hard stop and the trailing stop;
///    when they coincide it is reported as the trailing stop. If the stop and
///    the target are both inside the candle's range, the stop wins. Exits fill
///    at their level.
///    With quote-side exits on, every price in this rule is moved half the
///    candle's closing spread towards the side a close trades on: the bid for
///    a long, the ask for a short. Otherwise they are the recorded mid prices.
/// 2. Entry. An entry decided on the previous candle fills at this candle's
///    ask (long) or bid (short), unless the pair is cooling down, the spread
///    is too wide, the hour is outside the entry window, the candle is the
///    last before a gap (if so configured), or distances are ATR multiples and
///    the ATR is not positive; then the entry is dropped (it is decided again
///    if the signal persists). Stop, target and trail distances are fixed at
///    entry: pips, or multiples of the ATR at the candle the entry was decided
///    on. With risk sizing, the position is sized so the stop distance loses
///    the configured amount. A candle that fills an entry does nothing else:
///    no exit can occur on the entry candle, and rules 3 and 4 are skipped.
/// 3. Signal. The strategy's desired position at this candle's close is read.
///    Flat and wanting a position: enter on the next candle. In a position
///    the strategy no longer wants, and past the minimum hold: close now at
///    the bid (long) or ask (short), and enter the new direction next candle
///    if there is one. After a stop or target, the same direction is not
///    re-entered until the strategy's desired position has changed.
/// 4. Gap. On the last candle before a long gap in the data, close at the
///    bid/ask and cancel any pending entry.
///
/// At the end of the run an open position is closed on the last candle.
///
/// Levels are computed and compared in binary64, in one fixed order of
/// operations. A price that touches a stop "exactly" on paper may or may not
/// trigger it depending on a last-bit difference in the level, so the
/// arithmetic here is part of the specification, not an implementation detail.
/// </summary>
public sealed class FillSimulator
{
    private readonly double _pip;
    private readonly double _unitPnlPerPip;
    private readonly double _stopPipDistance;
    private readonly double _targetPipDistance;
    private readonly double _trailPipDistance;
    private readonly double _stopAtr, _targetAtr, _trailAtr, _riskPerTrade;
    private readonly bool _stopByAtr, _targetByAtr, _trailByAtr, _usesAtr, _riskSizing;
    private readonly bool _gapFills, _quoteSide, _noEntryBeforeGap, _limitHours;
    private readonly int _hourStart, _hourEnd;
    private readonly double _halfAssumedSpread;
    private readonly double _maxSpreadPips;
    private readonly bool _hasStop, _hasTarget, _hasTrail, _assumeSpread, _limitSpread, _flattenAtEnd;
    private readonly int _minHold;
    private readonly int _cooldown;
    private readonly List<Trade> _trades;

    private int _position;          // -1 short, 0 flat, +1 long
    private double _entryPrice;
    private int _entryIndex;
    private long _entryTime;
    private bool _stopSet, _targetSet;
    private double _stopLevel, _targetLevel;
    private int _pending;           // direction to enter on the next candle
    private int _blocked;           // direction that may not be re-entered yet
    private int _cooldownUntil = -1;
    private double _best;           // most favourable price since entry
    private double _trailDistance;  // fixed at entry
    private double _pnlPerPip;      // fixed at entry

    // The most recent candle, kept for the end-of-run close.
    private int _lastIndex = -1;
    private long _lastTime;
    private double _lastFillBid, _lastFillAsk;

    public FillSimulator(ExecutionConfig config, double pip, List<Trade> trades)
    {
        _pip = pip;
        _trades = trades;
        _unitPnlPerPip = _pnlPerPip = config.Units / 10000.0;
        _hasStop = config.HasStop;
        _hasTarget = config.HasTarget;
        _hasTrail = config.HasTrail;
        _stopByAtr = config.HasStopAtr;
        _targetByAtr = config.HasTargetAtr;
        _trailByAtr = config.HasTrailAtr;
        _usesAtr = config.UsesAtr;
        _stopAtr = config.StopAtr ?? 0;
        _targetAtr = config.TargetAtr ?? 0;
        _trailAtr = config.TrailAtr ?? 0;
        _stopPipDistance = _hasStop && !_stopByAtr ? config.StopPips!.Value * pip : 0;
        _targetPipDistance = _hasTarget && !_targetByAtr ? config.TargetPips!.Value * pip : 0;
        _trailPipDistance = _trailDistance = _hasTrail && !_trailByAtr ? config.TrailPips!.Value * pip : 0;
        _riskSizing = config.HasRiskSizing;
        _riskPerTrade = config.RiskPerTrade ?? 0;
        if (_riskSizing && !_hasStop) throw new ArgumentException("Risk sizing needs a stop.");
        _gapFills = config.GapFills;
        _quoteSide = config.QuoteSideExits;
        _noEntryBeforeGap = config.NoEntryBeforeGap;
        _limitHours = config.EntryHours.HasValue;
        _hourStart = config.EntryHours?.Start ?? 0;
        _hourEnd = config.EntryHours?.End ?? 0;
        _assumeSpread = config.AssumedSpreadPips.HasValue;
        _halfAssumedSpread = _assumeSpread ? config.AssumedSpreadPips!.Value * pip / 2.0 : 0;
        _limitSpread = config.MaxSpreadPips.HasValue;
        _maxSpreadPips = config.MaxSpreadPips ?? 0;
        _minHold = config.MinHold;
        _cooldown = config.Cooldown;
        _flattenAtEnd = config.FlattenAtEnd;
    }

    /// <summary>The pip size of a pair: 0.01 for yen crosses, 0.0001 otherwise.</summary>
    public static double PipSize(string symbol) =>
        symbol.ToUpperInvariant().EndsWith("_JPY", StringComparison.Ordinal) ? 0.01 : 0.0001;

    /// <summary>
    /// Advance by one candle. <paramref name="desired"/> is the strategy's
    /// desired position at this candle's close; <paramref name="gapAfter"/>
    /// says the next candle is more than the configured gap away;
    /// <paramref name="previousAtr"/> is the ATR at the previous candle's close
    /// (only read when distances are ATR multiples).
    /// </summary>
    public void OnBar(int index, long time, double open, double high, double low, double bid, double ask,
        int desired, bool gapAfter, double previousAtr = double.NaN)
    {
        double fillBid = bid, fillAsk = ask;
        if (_assumeSpread)
        {
            var mid = (ask + bid) / 2.0;
            fillAsk = mid + _halfAssumedSpread;
            fillBid = mid - _halfAssumedSpread;
        }
        _lastIndex = index;
        _lastTime = time;
        _lastFillBid = fillBid;
        _lastFillAsk = fillAsk;

        // 1) risk exits
        if (_position != 0)
        {
            double hi = high, lo = low, op = open;
            if (_quoteSide)
            {
                var half = (fillAsk - fillBid) / 2.0;
                var offset = _position == 1 ? -half : half;
                hi = high + offset;
                lo = low + offset;
                op = open + offset;
            }

            // 1a) a candle that opens beyond a level fills at the open
            if (_gapFills)
            {
                var armed = StopInForce(out var level, out var reason);
                if (_position == 1)
                {
                    if (armed && op <= level) { Close(index, time, op, reason); _blocked = 1; }
                    else if (_targetSet && op >= _targetLevel) { Close(index, time, op, ExitReason.Target); _blocked = 1; }
                }
                else
                {
                    if (armed && op >= level) { Close(index, time, op, reason); _blocked = -1; }
                    else if (_targetSet && op <= _targetLevel) { Close(index, time, op, ExitReason.Target); _blocked = -1; }
                }
            }

            // 1b) inside the candle
            if (_position == 1)
            {
                if (hi > _best) _best = hi;
                var armed = StopInForce(out var level, out var reason);
                if (armed && lo <= level)
                {
                    Close(index, time, level, reason);
                    _blocked = 1;
                }
                else if (_targetSet && hi >= _targetLevel)
                {
                    Close(index, time, _targetLevel, ExitReason.Target);
                    _blocked = 1;
                }
            }
            else if (_position == -1)
            {
                if (lo < _best) _best = lo;
                var armed = StopInForce(out var level, out var reason);
                if (armed && hi >= level)
                {
                    Close(index, time, level, reason);
                    _blocked = -1;
                }
                else if (_targetSet && lo <= _targetLevel)
                {
                    Close(index, time, _targetLevel, ExitReason.Target);
                    _blocked = -1;
                }
            }
        }

        // 2) fill the entry decided on the previous candle
        if (_position == 0 && _pending != 0)
        {
            var tooWide = _limitSpread && (ask - bid) / _pip > _maxSpreadPips;
            var inside = true;
            if (_limitHours)
            {
                var hour = (int)(time % 86400 / 3600);
                inside = _hourStart < _hourEnd
                    ? hour >= _hourStart && hour < _hourEnd
                    : hour >= _hourStart || hour < _hourEnd;
            }
            var beforeGap = _noEntryBeforeGap && gapAfter;
            var noAtr = _usesAtr && !(previousAtr > 0);
            if (index < _cooldownUntil || tooWide || !inside || beforeGap || noAtr)
            {
                _pending = 0;
            }
            else
            {
                var stopDistance = _stopByAtr ? _stopAtr * previousAtr : _stopPipDistance;
                var targetDistance = _targetByAtr ? _targetAtr * previousAtr : _targetPipDistance;
                _trailDistance = _trailByAtr ? _trailAtr * previousAtr : _trailPipDistance;
                if (_pending == 1)
                {
                    _entryPrice = fillAsk;
                    if (_hasStop) { _stopLevel = _entryPrice - stopDistance; _stopSet = true; }
                    if (_hasTarget) { _targetLevel = _entryPrice + targetDistance; _targetSet = true; }
                }
                else
                {
                    _entryPrice = fillBid;
                    if (_hasStop) { _stopLevel = _entryPrice + stopDistance; _stopSet = true; }
                    if (_hasTarget) { _targetLevel = _entryPrice - targetDistance; _targetSet = true; }
                }
                _pnlPerPip = _riskSizing ? _riskPerTrade / (stopDistance / _pip) : _unitPnlPerPip;
                _position = _pending;
                _entryIndex = index;
                _entryTime = time;
                // The trail starts from the entry price, or with quote-side exits
                // from the price the position could be closed at right now.
                _best = !_quoteSide ? _entryPrice : _position == 1 ? fillBid : fillAsk;
                _pending = 0;
                return;
            }
        }

        // 3) act on the desired position at this candle's close
        if (desired != _blocked) _blocked = 0;
        if (_position == 0)
        {
            if (desired != 0 && desired != _blocked) _pending = desired;
        }
        else if (desired != _position && index - _entryIndex >= _minHold)
        {
            Close(index, time, _position == 1 ? fillBid : fillAsk, ExitReason.Signal);
            if (desired != 0 && desired != _blocked) _pending = desired;
        }

        // 4) do not carry anything across a long gap
        if (gapAfter)
        {
            if (_position != 0) Close(index, time, _position == 1 ? fillBid : fillAsk, ExitReason.Gap);
            _pending = 0;
        }
    }

    /// <summary>End of the run: close an open position on the last candle seen.</summary>
    public void Finish()
    {
        if (_position != 0 && _flattenAtEnd && _lastIndex >= 0)
            Close(_lastIndex, _lastTime, _position == 1 ? _lastFillBid : _lastFillAsk, ExitReason.EndOfRun);
    }

    /// <summary>
    /// The tighter of the hard stop and the trailing stop, and which it is
    /// (the trail on a tie). False when neither is set.
    /// </summary>
    private bool StopInForce(out double level, out ExitReason reason)
    {
        var armed = _stopSet;
        level = _stopLevel;
        reason = ExitReason.Stop;
        if (_hasTrail)
        {
            var trail = _position == 1 ? _best - _trailDistance : _best + _trailDistance;
            if (!armed || (_position == 1 ? trail >= level : trail <= level))
            {
                level = trail;
                reason = ExitReason.Trail;
                armed = true;
            }
        }
        return armed;
    }

    private void Close(int index, long time, double price, ExitReason reason)
    {
        var pips = (price - _entryPrice) / _pip * _position;
        var pnl = pips * _pnlPerPip;
        _trades.Add(new Trade(_position, _entryTime, _entryPrice, time, price, pips, pnl,
            index - _entryIndex, reason));
        _position = 0;
        _stopSet = _targetSet = false;
        _cooldownUntil = index + _cooldown;
    }
}
