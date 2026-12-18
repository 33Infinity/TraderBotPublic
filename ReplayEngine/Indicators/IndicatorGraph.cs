using Trader.Replay.Numerics;

namespace Trader.Replay.Indicators;

/// <summary>A value that is recomputed once per candle.</summary>
public abstract class Node
{
    /// <summary>The value for the candle most recently pushed into the graph.</summary>
    public double Value = double.NaN;

    /// <summary>The expression this node computes, e.g. "ema(close,9)" or "lag(max(high,20),1)".</summary>
    public string Name { get; internal set; } = "";

    internal int Id;

    internal abstract void Update();
}

/// <summary>
/// The indicators of one pair, as a dataflow graph that is advanced one candle
/// at a time. Strategies ask the graph for the series they need; asking twice
/// for the same series returns the same node, so each indicator is computed
/// once per candle however many strategies read it. Nodes are evaluated in
/// creation order, which is a valid dependency order because a node can only
/// be created from nodes that already exist.
///
/// Every node holds O(window) state and never sees a future candle, so
/// nothing built on the graph can look ahead.
/// </summary>
public sealed class IndicatorGraph
{
    private readonly List<Node> _nodes = new();
    private readonly Dictionary<string, Node> _byKey = new(StringComparer.Ordinal);
    private Node[] _order = Array.Empty<Node>();

    public IndicatorGraph()
    {
        Open = Add("open", new Source());
        High = Add("high", new Source());
        Low = Add("low", new Source());
        Close = Add("close", new Source());
        Volume = Add("volume", new Source());
    }

    public Node Open { get; }
    public Node High { get; }
    public Node Low { get; }
    public Node Close { get; }
    public Node Volume { get; }

    public int NodeCount => _nodes.Count;

    /// <summary>Every node, in evaluation order.</summary>
    public IReadOnlyList<Node> Nodes => _nodes;

    /// <summary>Advance every node to the given candle.</summary>
    public void OnBar(double open, double high, double low, double close, double volume)
    {
        if (_order.Length != _nodes.Count) _order = _nodes.ToArray();
        Open.Value = open;
        High.Value = high;
        Low.Value = low;
        Close.Value = close;
        Volume.Value = volume;
        var order = _order;
        for (var i = 5; i < order.Length; i++) order[i].Update();
    }

    // ---- building blocks -------------------------------------------------

    /// <summary><c>x.ewm(span=n, adjust=False).mean()</c></summary>
    public Node Ema(Node x, int span) =>
        Get($"ema({x.Name},{span})", () => new EwmNode(x, Ewm.FromSpan(span)));

    public Node Ema(int span) => Ema(Close, span);

    /// <summary><c>x.ewm(alpha=1/n, adjust=False).mean()</c> (Wilder smoothing)</summary>
    public Node Wilder(Node x, int n) =>
        Get($"wilder({x.Name},{n})", () => new EwmNode(x, Ewm.FromReciprocalAlpha(n)));

    /// <summary><c>x.rolling(n).mean()</c></summary>
    public Node Sma(Node x, int n) => Get($"sma({x.Name},{n})", () => new MeanNode(x, n));

    public Node Sma(int n) => Sma(Close, n);

    /// <summary><c>x.rolling(n).std()</c></summary>
    public Node Std(Node x, int n) => Get($"std({x.Name},{n})", () => new StdNode(x, n));

    public Node Std(int n) => Std(Close, n);

    /// <summary><c>x.rolling(n).max()</c></summary>
    public Node Max(Node x, int n) => Get($"max({x.Name},{n})", () => new ExtremumNode(x, n, true));

    /// <summary><c>x.rolling(n).min()</c></summary>
    public Node Min(Node x, int n) => Get($"min({x.Name},{n})", () => new ExtremumNode(x, n, false));

    /// <summary><c>x.shift(k)</c></summary>
    public Node Lag(Node x, int k) => Get($"lag({x.Name},{k})", () => new LagNode(x, k));

    /// <summary><c>a - b</c></summary>
    public Node Sub(Node a, Node b) => Get($"sub({a.Name},{b.Name})", () => new SubNode(a, b));

    // ---- indicators ------------------------------------------------------

    /// <summary>Wilder RSI of the close; 50 while undefined.</summary>
    public Node Rsi(int n) => Get($"rsi({n})", () => new RsiNode(Close, n));

    /// <summary>max(high - low, |high - previous close|, |low - previous close|), ignoring undefined terms.</summary>
    public Node TrueRange() => Get("tr", () => new TrueRangeNode(High, Low, Close));

    public Node Atr(int n) => Wilder(TrueRange(), n);

    public Node MacdLine(int fast, int slow) => Sub(Ema(fast), Ema(slow));

    public Node MacdSignal(int fast, int slow, int signal) => Ema(MacdLine(fast, slow), signal);

    /// <summary>Stochastic %K: 100 * (close - lowest low) / (highest high - lowest low).</summary>
    public Node StochK(int n) =>
        Get($"stoch({n})", () => new StochNode(Close, Min(Low, n), Max(High, n)));

    /// <summary>Volume-weighted average of the typical price since the start of the run.</summary>
    public Node Vwap() => Get("vwap", () => new VwapNode(High, Low, Close, Volume));

    /// <summary>Average directional index; 0 while undefined.</summary>
    public Node Adx(int n) => Get($"adx({n})", () => new AdxNode(High, Low, Atr(n), n));

    /// <summary>Volume over its rolling mean.</summary>
    public Node VolumeRatio(int n) => Get($"volratio({n})", () => new RatioNode(Volume, Sma(Volume, n)));

    /// <summary><c>close.pct_change(n)</c></summary>
    public Node RateOfChange(int n) => Get($"roc({n})", () => new RocNode(Close, Lag(Close, n)));

    private Node Get(string key, Func<Node> create) =>
        _byKey.TryGetValue(key, out var node) ? node : Add(key, create());

    private Node Add(string key, Node node)
    {
        node.Id = _nodes.Count;
        node.Name = key;
        _nodes.Add(node);
        _byKey.Add(key, node);
        return node;
    }

    // ---- node types ------------------------------------------------------

    private sealed class Source : Node
    {
        internal override void Update() { }
    }

    private sealed class EwmNode : Node
    {
        private readonly Node _x;
        private Ewm _ewm;
        public EwmNode(Node x, Ewm ewm) { _x = x; _ewm = ewm; }
        internal override void Update() => Value = _ewm.Update(_x.Value);
    }

    private sealed class MeanNode : Node
    {
        private readonly Node _x;
        private readonly RollingMean _mean;
        public MeanNode(Node x, int n) { _x = x; _mean = new RollingMean(n); }
        internal override void Update() => Value = _mean.Update(_x.Value);
    }

    private sealed class StdNode : Node
    {
        private readonly Node _x;
        private readonly RollingVariance _variance;
        public StdNode(Node x, int n) { _x = x; _variance = new RollingVariance(n); }
        internal override void Update() => Value = _variance.UpdateStd(_x.Value);
    }

    private sealed class ExtremumNode : Node
    {
        private readonly Node _x;
        private readonly RollingExtremum _extremum;
        public ExtremumNode(Node x, int n, bool isMax) { _x = x; _extremum = new RollingExtremum(n, isMax); }
        internal override void Update() => Value = _extremum.Update(_x.Value);
    }

    private sealed class LagNode : Node
    {
        private readonly Node _x;
        private readonly double[] _ring;
        private long _index;
        public LagNode(Node x, int k)
        {
            if (k < 1) throw new ArgumentOutOfRangeException(nameof(k));
            _x = x;
            _ring = new double[k];
            Array.Fill(_ring, double.NaN);
        }
        internal override void Update()
        {
            var slot = (int)(_index++ % _ring.Length);
            Value = _ring[slot];
            _ring[slot] = _x.Value;
        }
    }

    private sealed class SubNode : Node
    {
        private readonly Node _a, _b;
        public SubNode(Node a, Node b) { _a = a; _b = b; }
        internal override void Update() => Value = _a.Value - _b.Value;
    }

    private sealed class RsiNode : Node
    {
        private readonly Node _x;
        private Ewm _gain, _loss;
        private double _previous = double.NaN;
        public RsiNode(Node x, int n)
        {
            _x = x;
            _gain = Ewm.FromReciprocalAlpha(n);
            _loss = Ewm.FromReciprocalAlpha(n);
        }
        internal override void Update()
        {
            var x = _x.Value;
            var delta = x - _previous;      // undefined on the first candle
            _previous = x;
            // gain = delta.clip(lower=0), loss = -delta.clip(upper=0); a zero move gives a loss of -0.0
            var gain = double.IsNaN(delta) ? double.NaN : delta >= 0.0 ? delta : 0.0;
            var loss = double.IsNaN(delta) ? double.NaN : -(delta <= 0.0 ? delta : 0.0);
            var averageGain = _gain.Update(gain);
            var averageLoss = _loss.Update(loss);
            var rs = averageGain / (averageLoss == 0.0 ? double.NaN : averageLoss);
            var rsi = 100 - 100 / (1 + rs);
            Value = double.IsNaN(rsi) ? 50.0 : rsi;
        }
    }

    private sealed class TrueRangeNode : Node
    {
        private readonly Node _high, _low, _close;
        private double _previousClose = double.NaN;
        public TrueRangeNode(Node high, Node low, Node close) { _high = high; _low = low; _close = close; }
        internal override void Update()
        {
            var high = _high.Value;
            var low = _low.Value;
            var range = high - low;
            var up = Math.Abs(high - _previousClose);
            var down = Math.Abs(low - _previousClose);
            _previousClose = _close.Value;
            var max = range;
            if (!double.IsNaN(up) && (double.IsNaN(max) || up > max)) max = up;
            if (!double.IsNaN(down) && (double.IsNaN(max) || down > max)) max = down;
            Value = max;
        }
    }

    private sealed class StochNode : Node
    {
        private readonly Node _close, _lowest, _highest;
        public StochNode(Node close, Node lowest, Node highest) { _close = close; _lowest = lowest; _highest = highest; }
        internal override void Update()
        {
            var lowest = _lowest.Value;
            var range = _highest.Value - lowest;
            if (range == 0.0) range = double.NaN;
            Value = 100 * (_close.Value - lowest) / range;
        }
    }

    private sealed class VwapNode : Node
    {
        private readonly Node _high, _low, _close, _volume;
        private CumulativeSum _cumulativeVolume, _cumulativePriceVolume;
        public VwapNode(Node high, Node low, Node close, Node volume)
        {
            _high = high; _low = low; _close = close; _volume = volume;
        }
        internal override void Update()
        {
            var typical = (_high.Value + _low.Value + _close.Value) / 3;
            var volume = _volume.Value == 0.0 ? double.NaN : _volume.Value;
            var cumulativeVolume = _cumulativeVolume.Update(volume);
            var cumulativePriceVolume = _cumulativePriceVolume.Update(typical * volume);
            Value = cumulativePriceVolume / cumulativeVolume;
        }
    }

    private sealed class AdxNode : Node
    {
        private readonly Node _high, _low, _atr;
        private Ewm _plus, _minus, _dx;
        private double _previousHigh = double.NaN, _previousLow = double.NaN;
        public AdxNode(Node high, Node low, Node atr, int n)
        {
            _high = high; _low = low; _atr = atr;
            _plus = Ewm.FromReciprocalAlpha(n);
            _minus = Ewm.FromReciprocalAlpha(n);
            _dx = Ewm.FromReciprocalAlpha(n);
        }
        internal override void Update()
        {
            var up = _high.Value - _previousHigh;
            var down = -(_low.Value - _previousLow);
            _previousHigh = _high.Value;
            _previousLow = _low.Value;
            var plusDm = up > down && up > 0 ? up : 0.0;
            var minusDm = down > up && down > 0 ? down : 0.0;
            var atr = _atr.Value == 0.0 ? double.NaN : _atr.Value;
            var plusDi = 100 * _plus.Update(plusDm) / atr;
            var minusDi = 100 * _minus.Update(minusDm) / atr;
            var sum = plusDi + minusDi;
            if (sum == 0.0) sum = double.NaN;
            var dx = 100 * Math.Abs(plusDi - minusDi) / sum;
            var adx = _dx.Update(dx);
            Value = double.IsNaN(adx) ? 0.0 : adx;
        }
    }

    private sealed class RatioNode : Node
    {
        private readonly Node _numerator, _denominator;
        public RatioNode(Node numerator, Node denominator) { _numerator = numerator; _denominator = denominator; }
        internal override void Update()
        {
            var denominator = _denominator.Value == 0.0 ? double.NaN : _denominator.Value;
            Value = _numerator.Value / denominator;
        }
    }

    private sealed class RocNode : Node
    {
        private readonly Node _x, _lagged;
        public RocNode(Node x, Node lagged) { _x = x; _lagged = lagged; }
        internal override void Update() => Value = _x.Value / _lagged.Value - 1;
    }
}
