namespace Trader.Replay.Execution;

/// <summary>
/// Turns one strategy's desired position into trades on one pair, one candle
/// at a time. A candle only says where price started, ended and how far it
/// ranged, not the path in between, so every question about what happened
/// inside it has to be answered by rule. The rules, in the order they are
/// applied to each candle:
///
/// 1. Risk exits on an open position. The best price since entry is first
///    advanced to this candle's favourable extreme, then the candle's adverse
///    extreme is tested against the stop. That assumes the favourable extreme
///    came first, which is the worse case for the position: the trailing stop
///    is as tight as this candle can make it before it is tested.
///    The stop in force is the tighter of the hard stop and the trailing stop;
///    when they coincide it is reported as the trailing stop. If the stop and
///    the target are both inside the candle's range, the stop wins. Exits fill
///    at their level.
/// 2. Entry. An entry decided on the previous candle fills at this candle's
///    ask (long) or bid (short), unless the pair is cooling down or the spread
///    is too wide, in which case the entry is dropped (it is decided again if
///    the signal persists). A candle that fills an entry does nothing else:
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
    private readonly double _pnlPerPip;
    private readonly double _stopDistance;
    private readonly double _targetDistance;
    private readonly double _trailDistance;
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

    // The most recent candle, kept for the end-of-run close.
    private int _lastIndex = -1;
    private long _lastTime;
    private double _lastFillBid, _lastFillAsk;

    public FillSimulator(ExecutionConfig config, double pip, List<Trade> trades)
    {
        _pip = pip;
        _trades = trades;
        _pnlPerPip = config.Units / 10000.0;
        _hasStop = config.HasStop;
        _hasTarget = config.HasTarget;
        _hasTrail = config.HasTrail;
        _stopDistance = _hasStop ? config.StopPips!.Value * pip : 0;
        _targetDistance = _hasTarget ? config.TargetPips!.Value * pip : 0;
        _trailDistance = _hasTrail ? config.TrailPips!.Value * pip : 0;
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
    /// says the next candle is more than the configured gap away.
    /// </summary>
    public void OnBar(int index, long time, double high, double low, double bid, double ask,
        int desired, bool gapAfter)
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
        if (_position == 1)
        {
            if (high > _best) _best = high;
            var armed = _stopSet;
            var level = _stopLevel;
            var reason = ExitReason.Stop;
            if (_hasTrail)
            {
                var trail = _best - _trailDistance;
                if (!armed || trail >= level)
                {
                    level = trail;
                    reason = ExitReason.Trail;
                    armed = true;
                }
            }
            if (armed && low <= level)
            {
                Close(index, time, level, reason);
                _blocked = 1;
            }
            else if (_targetSet && high >= _targetLevel)
            {
                Close(index, time, _targetLevel, ExitReason.Target);
                _blocked = 1;
            }
        }
        else if (_position == -1)
        {
            if (low < _best) _best = low;
            var armed = _stopSet;
            var level = _stopLevel;
            var reason = ExitReason.Stop;
            if (_hasTrail)
            {
                var trail = _best + _trailDistance;
                if (!armed || trail <= level)
                {
                    level = trail;
                    reason = ExitReason.Trail;
                    armed = true;
                }
            }
            if (armed && high >= level)
            {
                Close(index, time, level, reason);
                _blocked = -1;
            }
            else if (_targetSet && low <= _targetLevel)
            {
                Close(index, time, _targetLevel, ExitReason.Target);
                _blocked = -1;
            }
        }

        // 2) fill the entry decided on the previous candle
        if (_position == 0 && _pending != 0)
        {
            var tooWide = _limitSpread && (ask - bid) / _pip > _maxSpreadPips;
            if (index < _cooldownUntil || tooWide)
            {
                _pending = 0;
            }
            else
            {
                if (_pending == 1)
                {
                    _entryPrice = fillAsk;
                    if (_hasStop) { _stopLevel = _entryPrice - _stopDistance; _stopSet = true; }
                    if (_hasTarget) { _targetLevel = _entryPrice + _targetDistance; _targetSet = true; }
                }
                else
                {
                    _entryPrice = fillBid;
                    if (_hasStop) { _stopLevel = _entryPrice + _stopDistance; _stopSet = true; }
                    if (_hasTarget) { _targetLevel = _entryPrice - _targetDistance; _targetSet = true; }
                }
                _position = _pending;
                _entryIndex = index;
                _entryTime = time;
                _best = _entryPrice;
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
