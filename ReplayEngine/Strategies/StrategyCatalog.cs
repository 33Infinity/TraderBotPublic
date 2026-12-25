using System.Globalization;
using Trader.Replay.Indicators;

namespace Trader.Replay.Strategies;

/// <summary>
/// A strategy, advanced once per candle after the indicator graph: returns the
/// position it wants to hold given everything up to and including that candle's
/// close: +1 long, -1 short, 0 flat. It does not trade; the fill simulator
/// turns changes in this desired position into orders.
/// </summary>
public delegate int Signal();

/// <summary>A named strategy and how to wire it to a pair's indicator graph.</summary>
public sealed record StrategyDefinition(string Name, Func<IndicatorGraph, Signal> Build);

/// <summary>
/// The strategies the research backtester defines, as streaming state
/// machines. Comparisons are written exactly as the research code writes them
/// (strict or not, and in the same order), since a comparison that differs
/// only when two doubles are equal is still a different trade.
/// </summary>
public static class StrategyCatalog
{
    public static IReadOnlyList<StrategyDefinition> Simple { get; } = BuildSimple();
    public static IReadOnlyList<StrategyDefinition> Confluence { get; } = BuildConfluence();
    public static IReadOnlyList<StrategyDefinition> All { get; } = Simple.Concat(Confluence).ToArray();
    public static IReadOnlyList<StrategyDefinition> Sweep { get; } = BuildSweep();
    public static IReadOnlyList<StrategyDefinition> Adaptive { get; } = BuildAdaptive();

    public static IReadOnlyList<string> SetNames { get; } = new[] { "simple", "confluence", "all", "sweep", "adaptive" };

    public static IReadOnlyList<StrategyDefinition> Set(string name) => name switch
    {
        "simple" => Simple,
        "confluence" => Confluence,
        "all" => All,
        "sweep" => Sweep,
        "adaptive" => Adaptive,
        _ => throw new ArgumentException($"Unknown strategy set '{name}'. Known: {string.Join(", ", SetNames)}."),
    };

    // ---- the 15 single-indicator strategies -------------------------------

    private static StrategyDefinition[] BuildSimple() => new StrategyDefinition[]
    {
        new("ema_cross_9_21", g => Cross(g.Ema(9), g.Ema(21))),
        new("ema_cross_5_13", g => Cross(g.Ema(5), g.Ema(13))),
        new("ema_cross_20_50", g => Cross(g.Ema(20), g.Ema(50))),
        new("sma_price_20", g => Cross(g.Close, g.Sma(20))),
        new("macd_12_26_9", g => Cross(g.MacdLine(12, 26), g.MacdSignal(12, 26, 9))),
        new("rsi_reversion_14", g => RsiReversion(g, 14, 30, 70)),
        new("rsi_trend_14", g => RsiTrend(g, 14)),
        new("stoch_reversion_14", g => StochReversion(g, 14, 20, 80)),
        new("bollinger_reversion", g => BollingerReversion(g, 20, 2.0)),
        new("bollinger_breakout", g => BollingerBreakout(g, 20, 2.0)),
        new("donchian_breakout_20", g => DonchianBreakout(g, 20)),
        new("zscore_reversion_20", g => ZScoreReversion(g, 20, 2.0)),
        new("momentum_roc_10", g => { var roc = g.RateOfChange(10); return () => Sign(roc.Value); }),
        new("keltner_reversion", g => KeltnerReversion(g, 20, 1.5)),
        new("vwap_reversion", VwapReversion),
    };

    // ---- the 15 multi-indicator strategies --------------------------------

    private static StrategyDefinition[] BuildConfluence() => new StrategyDefinition[]
    {
        new("conf_ema_macd_rsi", g =>
        {
            Node e9 = g.Ema(9), e21 = g.Ema(21), ml = g.MacdLine(12, 26), ms = g.MacdSignal(12, 26, 9), r = g.Rsi(14);
            return () => State(e9.Value > e21.Value && ml.Value > ms.Value && r.Value > 50,
                               e9.Value < e21.Value && ml.Value < ms.Value && r.Value < 50);
        }),
        new("conf_ema_adx", g =>
        {
            Node e20 = g.Ema(20), e50 = g.Ema(50), a = g.Adx(14);
            return () => State(e20.Value > e50.Value && a.Value > 25, e20.Value < e50.Value && a.Value > 25);
        }),
        new("conf_ma_ribbon", g =>
        {
            Node c = g.Close, e9 = g.Ema(9), e21 = g.Ema(21), e50 = g.Ema(50);
            return () => State(c.Value > e9.Value && e9.Value > e21.Value && e21.Value > e50.Value,
                               c.Value < e9.Value && e9.Value < e21.Value && e21.Value < e50.Value);
        }),
        new("conf_macd_adx", g =>
        {
            Node ml = g.MacdLine(12, 26), ms = g.MacdSignal(12, 26, 9), a = g.Adx(14);
            return () => State(ml.Value > ms.Value && a.Value > 20, ml.Value < ms.Value && a.Value > 20);
        }),
        new("conf_ema_stoch_rsi", g =>
        {
            Node e9 = g.Ema(9), e21 = g.Ema(21), k = g.StochK(14), r = g.Rsi(14);
            return () => State(e9.Value > e21.Value && k.Value > 50 && r.Value > 50,
                               e9.Value < e21.Value && k.Value < 50 && r.Value < 50);
        }),
        new("conf_roc_ema_macd", g =>
        {
            Node roc = g.RateOfChange(10), e9 = g.Ema(9), e21 = g.Ema(21);
            Node ml = g.MacdLine(12, 26), ms = g.MacdSignal(12, 26, 9);
            return () => State(roc.Value > 0 && e9.Value > e21.Value && ml.Value > ms.Value,
                               roc.Value < 0 && e9.Value < e21.Value && ml.Value < ms.Value);
        }),
        new("conf_vwap_ema", g =>
        {
            Node c = g.Close, vw = g.Vwap(), e9 = g.Ema(9), e21 = g.Ema(21);
            return () => State(c.Value > vw.Value && e9.Value > e21.Value, c.Value < vw.Value && e9.Value < e21.Value);
        }),
        new("conf_sma_adx", g =>
        {
            Node c = g.Close, s = g.Sma(50), a = g.Adx(14);
            return () => State(c.Value > s.Value && a.Value > 25, c.Value < s.Value && a.Value > 25);
        }),
        new("conf_bbreak_adx", g =>
        {
            Node c = g.Close, mid = g.Sma(20), sd = g.Std(20), a = g.Adx(14);
            return () => State(c.Value > mid.Value + 2 * sd.Value && a.Value > 20,
                               c.Value < mid.Value - 2 * sd.Value && a.Value > 20);
        }),
        new("conf_donchian_vol", g =>
        {
            Node c = g.Close, hh = g.Lag(g.Max(g.High, 20), 1), ll = g.Lag(g.Min(g.Low, 20), 1), v = g.VolumeRatio(20);
            return () => State(c.Value > hh.Value && v.Value > 1.2, c.Value < ll.Value && v.Value > 1.2);
        }),
        new("conf_bb_rsi_revert", g =>
        {
            Node c = g.Close, mid = g.Sma(20), sd = g.Std(20), r = g.Rsi(14);
            return Revert(() => c.Value < mid.Value - 2 * sd.Value && r.Value < 35, () => c.Value >= mid.Value,
                          () => c.Value > mid.Value + 2 * sd.Value && r.Value > 65, () => c.Value <= mid.Value);
        }),
        new("conf_bb_stoch_rsi_rev", g =>
        {
            Node c = g.Close, mid = g.Sma(20), sd = g.Std(20), r = g.Rsi(14), k = g.StochK(14);
            return Revert(() => c.Value < mid.Value - 2 * sd.Value && r.Value < 30 && k.Value < 20, () => c.Value >= mid.Value,
                          () => c.Value > mid.Value + 2 * sd.Value && r.Value > 70 && k.Value > 80, () => c.Value <= mid.Value);
        }),
        new("conf_zscore_rsi_rev", g =>
        {
            Node c = g.Close, m = g.Sma(20), sd = g.Std(20), r = g.Rsi(14);
            double Z() => (c.Value - m.Value) / (sd.Value == 0.0 ? double.NaN : sd.Value);
            return Revert(() => Z() < -2 && r.Value < 35, () => Z() >= 0,
                          () => Z() > 2 && r.Value > 65, () => Z() <= 0);
        }),
        new("conf_keltner_rsi_rev", g =>
        {
            Node c = g.Close, mid = g.Ema(20), atr = g.Atr(20), r = g.Rsi(14);
            return Revert(() => c.Value < mid.Value - atr.Value * 1.5 && r.Value < 40, () => c.Value >= mid.Value,
                          () => c.Value > mid.Value + atr.Value * 1.5 && r.Value > 60, () => c.Value <= mid.Value);
        }),
        new("conf_rsi_stoch_rev", g =>
        {
            Node r = g.Rsi(14), k = g.StochK(14);
            return Revert(() => r.Value < 30 && k.Value < 20, () => r.Value >= 50,
                          () => r.Value > 70 && k.Value > 80, () => r.Value <= 50);
        }),
    };

    // ---- the 4 adaptive strategies: react to the volatility regime ---------

    private static StrategyDefinition[] BuildAdaptive() => new StrategyDefinition[]
    {
        // Bollinger bands come back out of the Keltner channel: take the side of
        // the mean the close is on, hold until the close crosses the EMA.
        new("squeeze_breakout_20", g =>
        {
            Node c = g.Close, mid = g.Sma(20), sd = g.Std(20), e = g.Ema(20), a = g.Atr(20);
            var was = false;
            var release = false;
            var step = Revert(() => release && c.Value > mid.Value, () => c.Value < e.Value,
                              () => release && c.Value < mid.Value, () => c.Value > e.Value);
            return () =>
            {
                var squeezed = mid.Value + 2.0 * sd.Value < e.Value + a.Value * 1.5 &&
                               mid.Value - 2.0 * sd.Value > e.Value - a.Value * 1.5;
                release = was && !squeezed;
                was = squeezed;
                return step();
            };
        }),
        // Follow the EMAs when ADX shows a trend, fade the bands when it shows
        // none, leave the position alone in between.
        new("regime_switch_adx", g =>
        {
            Node c = g.Close, fast = g.Ema(20), slow = g.Ema(50), mid = g.Sma(20), sd = g.Std(20), a = g.Adx(14);
            var position = 0;
            return () =>
            {
                if (a.Value > 25.0)
                {
                    position = fast.Value > slow.Value ? 1 : fast.Value < slow.Value ? -1 : 0;
                }
                else if (a.Value < 20.0 && !double.IsNaN(mid.Value))
                {
                    if (position == 0)
                    {
                        if (c.Value < mid.Value - 2.0 * sd.Value) position = 1;
                        else if (c.Value > mid.Value + 2.0 * sd.Value) position = -1;
                    }
                    else if (position == 1 && c.Value >= mid.Value) position = 0;
                    else if (position == -1 && c.Value <= mid.Value) position = 0;
                }
                return position;
            };
        }),
        // Stop-and-reverse on a line trailing 3 ATRs behind the close.
        new("atr_trend_14_3", g =>
        {
            Node c = g.Close, a = g.Atr(14);
            const double k = 3.0;
            var position = 0;
            var line = 0.0;
            var previous = double.NaN;
            var seen = false;
            return () =>
            {
                var close = c.Value;
                if (position == 0)
                {
                    if (seen)
                    {
                        if (close > previous) { position = 1; line = close - k * a.Value; }
                        else if (close < previous) { position = -1; line = close + k * a.Value; }
                    }
                }
                else if (position == 1)
                {
                    if (close < line) { position = -1; line = close + k * a.Value; }
                    else line = PythonMax(line, close - k * a.Value);
                }
                else
                {
                    if (close > line) { position = 1; line = close - k * a.Value; }
                    else line = PythonMin(line, close + k * a.Value);
                }
                previous = close;
                seen = true;
                return position;
            };
        }),
        // Channel breakout, only while ATR is above its own 50-candle average.
        new("donchian_expansion_20", g =>
        {
            Node c = g.Close, hh = g.Lag(g.Max(g.High, 20), 1), ll = g.Lag(g.Min(g.Low, 20), 1);
            Node a = g.Atr(14), average = g.Sma(g.Atr(14), 50);
            return () => State(c.Value > hh.Value && a.Value > average.Value, c.Value < ll.Value && a.Value > average.Value);
        }),
    };

    /// <summary>Python's <c>max(a, b)</c>: b only if it is strictly greater.</summary>
    private static double PythonMax(double a, double b) => b > a ? b : a;

    /// <summary>Python's <c>min(a, b)</c>: b only if it is strictly less.</summary>
    private static double PythonMin(double a, double b) => b < a ? b : a;

    // ---- the 71 strategies of the parameter sweep -------------------------

    private static StrategyDefinition[] BuildSweep()
    {
        var list = new List<StrategyDefinition>();
        foreach (var (f, s) in new[] { (5, 13), (8, 21), (9, 21), (10, 30), (12, 26), (20, 50), (5, 20), (9, 50) })
            list.Add(new($"ema_{f}_{s}", g => Cross(g.Ema(f), g.Ema(s))));
        foreach (var (f, s) in new[] { (10, 30), (20, 50), (50, 100) })
            list.Add(new($"sma_{f}_{s}", g => Cross(g.Sma(f), g.Sma(s))));
        foreach (var n in new[] { 7, 14, 21 })
            foreach (var (lo, hi) in new[] { (20, 80), (25, 75), (30, 70), (35, 65) })
                list.Add(new($"rsirev_{n}_{lo}_{hi}", g => RsiReversion(g, n, lo, hi)));
        foreach (var n in new[] { 9, 14 })
            list.Add(new($"rsitrend_{n}", g => RsiTrend(g, n)));
        foreach (var (n, k) in new[] { (20, 2.0), (20, 2.5), (14, 2.0), (30, 2.0) })
        {
            list.Add(new($"bbrev_{n}_{PythonFloat(k)}", g => BollingerReversion(g, n, k)));
            list.Add(new($"bbbreak_{n}_{PythonFloat(k)}", g => BollingerBreakout(g, n, k)));
        }
        foreach (var (n, lo, hi) in new[] { (14, 20, 80), (14, 25, 75), (9, 20, 80) })
            list.Add(new($"stochrev_{n}_{lo}_{hi}", g => StochReversion(g, n, lo, hi)));
        foreach (var (fast, slow, signal) in new[] { (12, 26, 9), (8, 21, 5), (5, 13, 4) })
            list.Add(new($"macd_{fast}_{slow}_{signal}",
                g => Cross(g.MacdLine(fast, slow), g.MacdSignal(fast, slow, signal))));
        foreach (var n in new[] { 20, 30, 50 })
            list.Add(new($"donch_{n}", g => DonchianBreakout(g, n)));
        foreach (var hold in new[] { 4, 8 })
        {
            list.Add(new($"engulf_{hold}", g => Engulfing(g, hold, false)));
            list.Add(new($"engulf_trend_{hold}", g => Engulfing(g, hold, true)));
            list.Add(new($"pinbar_{hold}", g => PinBar(g, hold)));
        }
        list.AddRange(Confluence);
        foreach (var ma in new[] { 50, 100 })
            foreach (var (buy, sell) in new[] { (40, 60), (35, 65) })
                list.Add(new($"tfrev_ma{ma}_rsi{buy}{sell}", g => TrendFilteredReversion(g, ma, 14, 20, 2.0, buy, sell)));
        foreach (var (lo, hi) in new[] { (30, 70), (25, 75) })
            list.Add(new($"triple_rev_{lo}{hi}", g => TripleAgreeReversion(g, 20, 14, 20, 2.0, lo, hi)));
        foreach (var (f, s) in new[] { (9, 21), (20, 50) })
            list.Add(new($"triple_trend_{f}{s}", g => TripleAgreeTrend(g, f, s, 14, 20)));
        return list.ToArray();
    }

    /// <summary>A float as Python prints it in an f-string: "2.0", "2.5".</summary>
    private static string PythonFloat(double value)
    {
        var text = value.ToString("R", CultureInfo.InvariantCulture);
        return text.Contains('.') || text.Contains('E') ? text : text + ".0";
    }

    // ---- shapes ------------------------------------------------------------

    /// <summary><c>np.sign(x).fillna(0)</c></summary>
    private static int Sign(double x) => double.IsNaN(x) ? 0 : Math.Sign(x);

    /// <summary>Long where the long condition holds, short where the short one does; short wins a tie.</summary>
    private static int State(bool wantLong, bool wantShort) => wantShort ? -1 : wantLong ? 1 : 0;

    /// <summary>Stop-and-reverse: long while fast is above slow, short while below.</summary>
    private static Signal Cross(Node fast, Node slow) => () => Sign(fast.Value - slow.Value);

    /// <summary>
    /// Enter on a trigger and hold until the exit condition, ignoring everything
    /// in between. <paramref name="undefined"/> leaves the position as it is.
    /// </summary>
    private static Signal Revert(Func<bool> enterLong, Func<bool> exitLong, Func<bool> enterShort,
        Func<bool> exitShort, Func<bool>? undefined = null)
    {
        var position = 0;
        return () =>
        {
            if (undefined is not null && undefined()) return position;
            if (position == 0)
            {
                if (enterLong()) position = 1;
                else if (enterShort()) position = -1;
            }
            else if (position == 1 && exitLong()) position = 0;
            else if (position == -1 && exitShort()) position = 0;
            return position;
        };
    }

    private static Signal RsiReversion(IndicatorGraph g, int n, double lo, double hi)
    {
        var r = g.Rsi(n);
        return Revert(() => r.Value < lo, () => r.Value >= 50, () => r.Value > hi, () => r.Value <= 50);
    }

    private static Signal RsiTrend(IndicatorGraph g, int n)
    {
        var r = g.Rsi(n);
        return () => Sign(r.Value - 50);
    }

    private static Signal StochReversion(IndicatorGraph g, int n, double lo, double hi)
    {
        var k = g.StochK(n);
        return Revert(() => k.Value < lo, () => k.Value >= 50, () => k.Value > hi, () => k.Value <= 50,
            () => double.IsNaN(k.Value));
    }

    private static Signal BollingerReversion(IndicatorGraph g, int n, double k)
    {
        Node c = g.Close, mid = g.Sma(n), sd = g.Std(n);
        return Revert(() => c.Value < mid.Value - k * sd.Value, () => c.Value >= mid.Value,
            () => c.Value > mid.Value + k * sd.Value, () => c.Value <= mid.Value,
            () => double.IsNaN(mid.Value));
    }

    private static Signal BollingerBreakout(IndicatorGraph g, int n, double k)
    {
        Node c = g.Close, mid = g.Sma(n), sd = g.Std(n);
        return () =>
        {
            if (double.IsNaN(mid.Value)) return 0;
            return State(c.Value > mid.Value + k * sd.Value, c.Value < mid.Value - k * sd.Value);
        };
    }

    private static Signal DonchianBreakout(IndicatorGraph g, int n)
    {
        Node c = g.Close, hh = g.Lag(g.Max(g.High, n), 1), ll = g.Lag(g.Min(g.Low, n), 1);
        return () =>
        {
            if (double.IsNaN(hh.Value) || double.IsNaN(ll.Value)) return 0;
            return State(c.Value > hh.Value, c.Value < ll.Value);
        };
    }

    private static Signal ZScoreReversion(IndicatorGraph g, int n, double z)
    {
        Node c = g.Close, m = g.Sma(n), sd = g.Std(n);
        double Z() => (c.Value - m.Value) / (sd.Value == 0.0 ? double.NaN : sd.Value);
        return Revert(() => Z() < -z, () => Z() >= 0, () => Z() > z, () => Z() <= 0, () => double.IsNaN(Z()));
    }

    private static Signal KeltnerReversion(IndicatorGraph g, int n, double multiplier)
    {
        Node c = g.Close, mid = g.Ema(n), atr = g.Atr(n);
        return Revert(() => c.Value < mid.Value - atr.Value * multiplier, () => c.Value >= mid.Value,
            () => c.Value > mid.Value + atr.Value * multiplier, () => c.Value <= mid.Value,
            () => double.IsNaN(mid.Value) || double.IsNaN(mid.Value + atr.Value * multiplier));
    }

    private static Signal VwapReversion(IndicatorGraph g)
    {
        Node c = g.Close, vw = g.Vwap();
        // Fade a move of more than 0.15% away from the session VWAP back to it.
        return Revert(() => c.Value < vw.Value - vw.Value * 0.0015, () => c.Value >= vw.Value,
            () => c.Value > vw.Value + vw.Value * 0.0015, () => c.Value <= vw.Value,
            () => double.IsNaN(vw.Value));
    }

    /// <summary>Hold a one-candle signal for a fixed number of candles; a new signal restarts the count.</summary>
    private static Signal Hold(Func<int> trigger, int bars)
    {
        var current = 0;
        var left = 0;
        return () =>
        {
            var s = trigger();
            if (s != 0)
            {
                current = s;
                left = bars;
            }
            if (left > 0)
            {
                left--;
                return current;
            }
            current = 0;
            return 0;
        };
    }

    private static Signal Engulfing(IndicatorGraph g, int hold, bool trendFilter)
    {
        Node o = g.Open, c = g.Close, po = g.Lag(g.Open, 1), pc = g.Lag(g.Close, 1);
        var e = trendFilter ? g.Ema(50) : null;
        return Hold(() =>
        {
            var bull = c.Value > o.Value && pc.Value < po.Value && c.Value >= po.Value && o.Value <= pc.Value;
            var bear = c.Value < o.Value && pc.Value > po.Value && c.Value <= po.Value && o.Value >= pc.Value;
            var signal = State(bull, bear);
            // With the filter, only take a pattern in the direction of the 50-EMA.
            if (e is not null && ((signal > 0 && c.Value < e.Value) || (signal < 0 && c.Value > e.Value))) signal = 0;
            return signal;
        }, hold);
    }

    private static Signal PinBar(IndicatorGraph g, int hold)
    {
        Node o = g.Open, h = g.High, l = g.Low, c = g.Close;
        return Hold(() =>
        {
            var range = h.Value - l.Value;
            if (range == 0) range = double.NaN;
            var body = Math.Abs(c.Value - o.Value);
            var upper = h.Value - (o.Value > c.Value ? o.Value : c.Value);
            var lower = (o.Value < c.Value ? o.Value : c.Value) - l.Value;
            var bull = lower > 2 * body && lower / range > 0.5;     // long lower wick
            var bear = upper > 2 * body && upper / range > 0.5;     // long upper wick
            return State(bull, bear);
        }, hold);
    }

    private static Signal TrendFilteredReversion(IndicatorGraph g, int maN, int rsiN, int bbN, double bbK,
        double rsiBuy, double rsiSell)
    {
        Node c = g.Close, ma = g.Ema(maN), r = g.Rsi(rsiN), mid = g.Sma(bbN), sd = g.Std(bbN);
        // The average sets the regime; RSI and the band time the entry within it.
        return Revert(
            () => c.Value > ma.Value && r.Value < rsiBuy && c.Value < mid.Value - bbK * sd.Value,
            () => c.Value >= mid.Value,
            () => c.Value < ma.Value && r.Value > rsiSell && c.Value > mid.Value + bbK * sd.Value,
            () => c.Value <= mid.Value,
            () => double.IsNaN(mid.Value) || double.IsNaN(ma.Value));
    }

    private static Signal TripleAgreeReversion(IndicatorGraph g, int maN, int rsiN, int bbN, double bbK,
        double rsiLo, double rsiHi)
    {
        Node c = g.Close, ma = g.Ema(maN), r = g.Rsi(rsiN), mid = g.Sma(bbN), sd = g.Std(bbN);
        return Revert(
            () => c.Value < mid.Value - bbK * sd.Value && r.Value < rsiLo && c.Value < ma.Value,
            () => c.Value >= mid.Value,
            () => c.Value > mid.Value + bbK * sd.Value && r.Value > rsiHi && c.Value > ma.Value,
            () => c.Value <= mid.Value,
            () => double.IsNaN(mid.Value) || double.IsNaN(ma.Value));
    }

    private static Signal TripleAgreeTrend(IndicatorGraph g, int fast, int slow, int rsiN, int bbN)
    {
        Node c = g.Close, ef = g.Ema(fast), es = g.Ema(slow), r = g.Rsi(rsiN), mid = g.Sma(bbN);
        return () => State(ef.Value > es.Value && r.Value > 50 && c.Value > mid.Value,
                           ef.Value < es.Value && r.Value < 50 && c.Value < mid.Value);
    }
}
