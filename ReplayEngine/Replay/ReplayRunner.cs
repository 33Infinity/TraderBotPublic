using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using Trader.Replay.Data;
using Trader.Replay.Execution;
using Trader.Replay.Indicators;
using Trader.Replay.Strategies;

namespace Trader.Replay;

public sealed record ReplayOptions
{
    /// <summary>Worker threads; 0 means one per processor. The results do not depend on it.</summary>
    public int Threads { get; init; }

    /// <summary>If set, each configuration's ledgers are written to &lt;dir&gt;/&lt;config&gt;/&lt;PAIR&gt;.csv.</summary>
    public string? LedgerDirectory { get; init; }
}

public sealed record SymbolResult(string Symbol, long Trades, string Digest, long PipHundredths);

public sealed record StrategyResult(string Strategy, long Trades, long Wins, long PipHundredths);

public sealed record ConfigResult(
    RunConfig Config,
    long Trades,
    string Fingerprint,
    long PipHundredths,
    IReadOnlyList<SymbolResult> Symbols,
    IReadOnlyList<StrategyResult> Strategies);

public sealed record ReplayReport(
    IReadOnlyList<ConfigResult> Configs,
    long Bars,
    long StrategyBarSteps,
    long FillSteps,
    double Seconds,
    int Threads);

/// <summary>
/// Replays recorded candles through strategies and the fill simulator.
///
/// Work is split by pair. Within a pair everything is strictly sequential and
/// streaming: for each candle the indicator graph advances, every strategy
/// states its desired position, and every configuration's fill simulator
/// reacts, before the next candle is looked at. The only thing read ahead is
/// the next candle's timestamp, to recognise the last candle before a gap,
/// which in live trading is known from the market calendar.
///
/// Configurations that use the same candles and strategies share one pass, so
/// indicators and signals are computed once however many fill models are run.
///
/// Pairs run in parallel and never share mutable state, and each pair's
/// ledger is hashed on its own, so the output is byte-identical for any
/// thread count.
/// </summary>
public static class ReplayRunner
{
    private const string ContinuousSession = "";

    public static ReplayReport Run(DataSet data, IReadOnlyList<RunConfig> configs, ReplayOptions? options = null)
    {
        options ??= new ReplayOptions();
        foreach (var c in configs) c.Validate();
        var threads = options.Threads > 0 ? options.Threads : Environment.ProcessorCount;
        var clock = Stopwatch.StartNew();

        // Configurations sharing candles and strategies are replayed in one pass.
        var passes = configs
            .Select((config, index) => (config, index))
            .GroupBy(x => (x.config.Continuous, x.config.Timeframe, x.config.StrategySet))
            .Select(g => g.ToArray())
            .ToArray();

        var symbols = data.Symbols;
        var work = new List<(int Pass, int Symbol)>();
        for (var p = 0; p < passes.Length; p++)
            for (var s = 0; s < symbols.Count; s++)
                work.Add((p, s));

        var outcomes = new PairOutcome[passes.Length][];
        for (var p = 0; p < passes.Length; p++) outcomes[p] = new PairOutcome[symbols.Count];

        Parallel.ForEach(work, new ParallelOptions { MaxDegreeOfParallelism = threads }, item =>
        {
            var pass = passes[item.Pass].Select(x => x.config).ToArray();
            outcomes[item.Pass][item.Symbol] = ReplayPair(data, symbols[item.Symbol], pass, options.LedgerDirectory);
        });

        var results = new ConfigResult[configs.Count];
        long bars = 0, strategySteps = 0, fillSteps = 0;
        for (var p = 0; p < passes.Length; p++)
        {
            foreach (var outcome in outcomes[p])
            {
                bars += outcome.Bars;
                strategySteps += outcome.Bars * outcome.StrategyCount;
                fillSteps += outcome.Bars * outcome.StrategyCount * passes[p].Length;
            }
            for (var c = 0; c < passes[p].Length; c++)
            {
                var (config, index) = passes[p][c];
                var definitions = StrategyCatalog.Set(config.StrategySet);
                var perSymbol = new List<SymbolResult>();
                var totals = definitions.Select(_ => new StrategyTotals()).ToArray();
                using var combined = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
                long trades = 0, pips = 0;
                for (var s = 0; s < symbols.Count; s++)
                {
                    var o = outcomes[p][s];
                    combined.AppendData(o.Digests[c]);
                    perSymbol.Add(new SymbolResult(symbols[s], o.Trades[c], Hex(o.Digests[c]), o.PipHundredths[c]));
                    trades += o.Trades[c];
                    pips += o.PipHundredths[c];
                    for (var k = 0; k < totals.Length; k++) totals[k].Add(o.Totals[c][k]);
                }
                results[index] = new ConfigResult(config, trades, Hex(combined.GetHashAndReset()), pips, perSymbol,
                    definitions.Select((d, k) => new StrategyResult(d.Name, totals[k].Trades, totals[k].Wins,
                        totals[k].PipHundredths)).ToArray());
            }
        }

        clock.Stop();
        return new ReplayReport(results, bars, strategySteps, fillSteps, clock.Elapsed.TotalSeconds, threads);
    }

    /// <summary>
    /// A configuration's fingerprint: SHA-256 over the per-pair ledger digests
    /// in pair order. It changes if any byte of any pair's ledger changes.
    /// </summary>
    public static string CombineDigests(IEnumerable<string> digestsInSymbolOrder)
    {
        using var combined = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        foreach (var d in digestsInSymbolOrder) combined.AppendData(Convert.FromHexString(d));
        return Hex(combined.GetHashAndReset());
    }

    private sealed class PairOutcome
    {
        public long Bars;
        public int StrategyCount;
        public long[] Trades = Array.Empty<long>();
        public long[] PipHundredths = Array.Empty<long>();
        public byte[][] Digests = Array.Empty<byte[]>();
        public StrategyTotals[][] Totals = Array.Empty<StrategyTotals[]>();
    }

    /// <summary>The runs a pair is replayed as: one per session, or one over everything.</summary>
    public static IEnumerable<(string Session, Bars Bars)> Runs(DataSet data, string symbol, bool continuous, int timeframe)
    {
        if (continuous)
        {
            yield return (ContinuousSession, Resampler.Resample(data.Continuous(symbol), timeframe));
            yield break;
        }
        foreach (var (session, bars) in data.SessionsOf(symbol))
            yield return (session, Resampler.Resample(bars, timeframe));
    }

    private static PairOutcome ReplayPair(DataSet data, string symbol, RunConfig[] configs, string? ledgerDirectory)
    {
        var first = configs[0];
        var definitions = StrategyCatalog.Set(first.StrategySet);
        var strategyCount = definitions.Count;
        var configCount = configs.Length;
        var pip = FillSimulator.PipSize(symbol);
        var symbolText = Encoding.UTF8.GetBytes(symbol);
        var strategyText = definitions.Select(d => Encoding.UTF8.GetBytes(d.Name)).ToArray();
        var executions = configs.Select(c => c.Execution).ToArray();

        var writers = new LedgerWriter[configCount];
        var totals = new StrategyTotals[configCount][];
        var trades = new List<Trade>[configCount][];
        for (var c = 0; c < configCount; c++)
        {
            var path = ledgerDirectory is null ? null : Path.Combine(ledgerDirectory, configs[c].Name, symbol + ".csv");
            writers[c] = new LedgerWriter(path);
            totals[c] = definitions.Select(_ => new StrategyTotals()).ToArray();
            trades[c] = definitions.Select(_ => new List<Trade>()).ToArray();
        }

        var outcome = new PairOutcome { StrategyCount = strategyCount };
        var simulators = new FillSimulator[configCount * strategyCount];
        var desired = new int[strategyCount];
        var gapHours = executions.Select(e => e.HasGapRule ? e.FlatGapHours!.Value : double.NaN).ToArray();
        var anyGapRule = executions.Any(e => e.HasGapRule);

        foreach (var (session, bars) in Runs(data, symbol, first.Continuous, first.Timeframe))
        {
            var n = bars.Count;
            outcome.Bars += n;

            // Fresh indicator and strategy state for every run.
            var graph = new IndicatorGraph();
            var signals = definitions.Select(d => d.Build(graph)).ToArray();
            // ATR for the configurations whose distances are ATR multiples; asked for
            // after the strategies, so the nodes the strategies read are unaffected.
            var atrNodes = executions.Select(e => e.UsesAtr ? graph.Atr(e.AtrPeriod) : null).ToArray();
            var previousAtr = new double[configCount];
            Array.Fill(previousAtr, double.NaN);
            for (var c = 0; c < configCount; c++)
                for (var s = 0; s < strategyCount; s++)
                {
                    trades[c][s].Clear();
                    simulators[c * strategyCount + s] = new FillSimulator(executions[c], pip, trades[c][s]);
                }

            long[] time = bars.Time;
            double[] open = bars.Open, high = bars.High, low = bars.Low, close = bars.Close;
            double[] volume = bars.Volume, bid = bars.Bid, ask = bars.Ask;

            for (var i = 0; i < n; i++)
            {
                graph.OnBar(open[i], high[i], low[i], close[i], volume[i]);
                for (var s = 0; s < strategyCount; s++) desired[s] = signals[s]();

                // Hours to the next candle; the only look-ahead, and only at the clock.
                var hoursToNext = anyGapRule && i + 1 < n ? (time[i + 1] - time[i]) / 3600.0 : 0.0;
                for (var c = 0; c < configCount; c++)
                {
                    var gapAfter = hoursToNext > gapHours[c];
                    var offset = c * strategyCount;
                    var atr = previousAtr[c];
                    for (var s = 0; s < strategyCount; s++)
                        simulators[offset + s].OnBar(i, time[i], open[i], high[i], low[i], bid[i], ask[i], desired[s], gapAfter, atr);
                    if (atrNodes[c] is { } node) previousAtr[c] = node.Value;
                }
            }

            var sessionText = Encoding.UTF8.GetBytes(session);
            for (var c = 0; c < configCount; c++)
                for (var s = 0; s < strategyCount; s++)
                {
                    simulators[c * strategyCount + s].Finish();
                    foreach (var trade in trades[c][s])
                        writers[c].Write(sessionText, symbolText, strategyText[s], trade, totals[c][s]);
                }
        }

        outcome.Trades = writers.Select(w => w.Trades).ToArray();
        outcome.PipHundredths = writers.Select(w => w.PipHundredths).ToArray();
        outcome.Digests = writers.Select(w => w.Complete()).ToArray();
        outcome.Totals = totals;
        foreach (var w in writers) w.Dispose();
        return outcome;
    }

    private static string Hex(byte[] bytes) => Convert.ToHexString(bytes).ToLowerInvariant();
}
