using System.Buffers.Binary;
using System.Text.Json;
using Trader.Replay.Data;
using Trader.Replay.Indicators;
using Trader.Replay.Strategies;

namespace Trader.Replay;

/// <summary>
/// Writes everything the engine computes before a fill is simulated (the
/// candles it replays, every indicator value and every strategy's desired
/// position) so that it can be compared, value by value and bit by bit, with
/// an independent implementation. This is what localises a ledger mismatch to
/// the first candle and the first series that differ.
/// </summary>
public static class SignalDump
{
    /// <summary>
    /// Writes &lt;directory&gt;/&lt;PAIR&gt;.bin and index.json. Each row of a .bin
    /// file is little-endian: the open time as int64 seconds, then one float64
    /// per column listed in the index (strategy positions as -1, 0 or 1).
    /// </summary>
    public static void Write(DataSet data, bool continuous, int timeframe, string strategySet, string directory,
        int threads = 0)
    {
        Directory.CreateDirectory(directory);
        var definitions = StrategyCatalog.Set(strategySet);
        var columns = Array.Empty<string>();
        var runs = new Dictionary<string, object>();
        var gate = new object();

        Parallel.ForEach(data.Symbols,
            new ParallelOptions { MaxDegreeOfParallelism = threads > 0 ? threads : Environment.ProcessorCount },
            symbol =>
            {
                var symbolRuns = new List<object>();
                string[] names = Array.Empty<string>();
                using (var file = new FileStream(Path.Combine(directory, symbol + ".bin"), FileMode.Create,
                           FileAccess.Write, FileShare.None, 1 << 20))
                {
                    foreach (var (session, bars) in ReplayRunner.Runs(data, symbol, continuous, timeframe))
                    {
                        var graph = new IndicatorGraph();
                        var signals = definitions.Select(d => d.Build(graph)).ToArray();
                        var nodes = graph.Nodes;
                        names = new[] { "bid", "ask" }
                            .Concat(nodes.Select(n => n.Name))
                            .Concat(definitions.Select(d => "signal:" + d.Name))
                            .ToArray();
                        var row = new byte[8 * (1 + names.Length)];
                        for (var i = 0; i < bars.Count; i++)
                        {
                            graph.OnBar(bars.Open[i], bars.High[i], bars.Low[i], bars.Close[i], bars.Volume[i]);
                            var at = 0;
                            BinaryPrimitives.WriteInt64LittleEndian(row.AsSpan(at), bars.Time[i]); at += 8;
                            BinaryPrimitives.WriteDoubleLittleEndian(row.AsSpan(at), bars.Bid[i]); at += 8;
                            BinaryPrimitives.WriteDoubleLittleEndian(row.AsSpan(at), bars.Ask[i]); at += 8;
                            foreach (var node in nodes)
                            {
                                BinaryPrimitives.WriteDoubleLittleEndian(row.AsSpan(at), node.Value);
                                at += 8;
                            }
                            foreach (var signal in signals)
                            {
                                BinaryPrimitives.WriteDoubleLittleEndian(row.AsSpan(at), signal());
                                at += 8;
                            }
                            file.Write(row);
                        }
                        symbolRuns.Add(new { session = session.Length == 0 ? "period" : session, rows = bars.Count });
                    }
                }
                lock (gate)
                {
                    runs[symbol] = symbolRuns;
                    columns = names;
                }
            });

        var index = new
        {
            mode = continuous ? "continuous" : "perday",
            timeframe,
            strategy_set = strategySet,
            columns,
            runs = data.Symbols.ToDictionary(s => s, s => runs[s]),
        };
        File.WriteAllText(Path.Combine(directory, "index.json"),
            JsonSerializer.Serialize(index, new JsonSerializerOptions { WriteIndented = true }));
    }
}
