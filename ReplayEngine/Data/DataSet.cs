using System.Security.Cryptography;
using System.Text;

namespace Trader.Replay.Data;

/// <summary>
/// A recorded set of candle files, organised for replay: for each pair, its
/// sessions in order, each session's candles in time order.
///
/// A file is one session and is named after the earliest calendar day it
/// contains, so a 24-hour file that crosses midnight stays one session.
/// </summary>
public sealed class DataSet
{
    private readonly Dictionary<string, List<(string Session, Bars Bars)>> _bySymbol;

    private DataSet(Dictionary<string, List<(string, Bars)>> bySymbol, string fingerprint, int files, long bars)
    {
        _bySymbol = bySymbol;
        Symbols = bySymbol.Keys.OrderBy(s => s, StringComparer.Ordinal).ToArray();
        Sessions = bySymbol.Values.SelectMany(v => v.Select(x => x.Item1)).Distinct()
            .OrderBy(s => s, StringComparer.Ordinal).ToArray();
        Fingerprint = fingerprint;
        FileCount = files;
        BarCount = bars;
    }

    /// <summary>Pairs, in ordinal order.</summary>
    public IReadOnlyList<string> Symbols { get; }

    /// <summary>Session days, in order.</summary>
    public IReadOnlyList<string> Sessions { get; }

    /// <summary>
    /// SHA-256 of the manifest "&lt;sha256 of file&gt;  &lt;file name&gt;\n" over the files
    /// in name order: the output of <c>sha256sum</c> run on them, hashed again.
    /// </summary>
    public string Fingerprint { get; }

    public int FileCount { get; }

    public long BarCount { get; }

    /// <summary>The sessions of one pair, in session order.</summary>
    public IReadOnlyList<(string Session, Bars Bars)> SessionsOf(string symbol) => _bySymbol[symbol];

    /// <summary>All of one pair's candles as a single series.</summary>
    public Bars Continuous(string symbol)
    {
        var bars = Bars.Concat(_bySymbol[symbol].Select(x => x.Bars).ToList()).SortedByTime();
        RequireIncreasing(bars.Time, $"{symbol} (all sessions)");
        return bars;
    }

    /// <summary>The <c>*.csv</c> files of a folder, or the one file given, in ordinal path order.</summary>
    public static string[] ResolveFiles(string path)
    {
        if (Directory.Exists(path))
        {
            var files = Directory.GetFiles(path, "*.csv");
            Array.Sort(files, StringComparer.Ordinal);
            if (files.Length == 0) throw new FileNotFoundException($"No *.csv files in '{path}'.");
            return files;
        }
        if (File.Exists(path)) return new[] { path };
        throw new FileNotFoundException($"No such file or folder: '{path}'.");
    }

    public static DataSet Load(string path, string? day = null, int threads = 0) =>
        Load(ResolveFiles(path), day, threads);

    /// <summary>
    /// Load candle files. The result does not depend on the order the files
    /// are listed in or on <paramref name="threads"/>.
    /// </summary>
    public static DataSet Load(IEnumerable<string> paths, string? day = null, int threads = 0)
    {
        var files = paths.ToArray();
        Array.Sort(files, StringComparer.Ordinal);
        if (files.Length == 0) throw new ArgumentException("No candle files given.", nameof(paths));

        var parsed = new CandleFile[files.Length];
        var options = new ParallelOptions { MaxDegreeOfParallelism = threads > 0 ? threads : Environment.ProcessorCount };
        try
        {
            Parallel.For(0, files.Length, options, i => parsed[i] = CandleCsv.Read(files[i]));
        }
        catch (AggregateException e) when (e.InnerExceptions.All(x => x is FormatException or IOException))
        {
            // Report the first broken file in name order, whichever thread found it.
            throw e.InnerExceptions.OrderBy(x => x.Message, StringComparer.Ordinal).First();
        }

        var manifest = new StringBuilder();
        foreach (var f in parsed) manifest.Append(f.Sha256Hex).Append("  ").Append(f.Name).Append('\n');
        var fingerprint = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(manifest.ToString())))
            .ToLowerInvariant();

        var withRowId = parsed.Count(f => f.HasRowId);
        if (withRowId != 0 && withRowId != parsed.Length)
            throw new FormatException("Some files have a RowId column and some do not; cannot tell overlapping candles apart.");
        var seenRowIds = withRowId > 0 ? new HashSet<long>() : null;

        // (symbol, session) -> rows, in file order then row order.
        var groups = new Dictionary<(string Symbol, string Session), List<(int File, int Row)>>();
        for (var f = 0; f < parsed.Length; f++)
        {
            var file = parsed[f];
            var lists = new List<(int, int)>?[file.Symbols.Count];
            var keep = day is null || file.Session == day;
            for (var r = 0; r < file.Count; r++)
            {
                // A candle that appears in two overlapping files is taken once.
                if (seenRowIds is not null && !seenRowIds.Add(file.RowId[r])) continue;
                if (!keep) continue;
                var list = lists[file.Symbol[r]];
                if (list is null)
                {
                    var key = (file.Symbols[file.Symbol[r]], file.Session);
                    if (!groups.TryGetValue(key, out list)) groups.Add(key, list = new List<(int, int)>());
                    lists[file.Symbol[r]] = list;
                }
                list.Add((f, r));
            }
        }

        var bySymbol = new Dictionary<string, List<(string, Bars)>>(StringComparer.Ordinal);
        long total = 0;
        foreach (var (key, rows) in groups.OrderBy(g => g.Key.Symbol, StringComparer.Ordinal)
                     .ThenBy(g => g.Key.Session, StringComparer.Ordinal))
        {
            var bars = Gather(parsed, rows, $"{key.Symbol} session {key.Session}");
            if (!bySymbol.TryGetValue(key.Symbol, out var sessions))
                bySymbol.Add(key.Symbol, sessions = new List<(string, Bars)>());
            sessions.Add((key.Session, bars));
            total += bars.Count;
        }
        if (total == 0) throw new FormatException(day is null ? "No candles." : $"No candles for day {day}.");
        return new DataSet(bySymbol, fingerprint, parsed.Length, total);
    }

    private static Bars Gather(CandleFile[] parsed, List<(int File, int Row)> rows, string what)
    {
        var n = rows.Count;
        var order = new int[n];
        var sorted = true;
        for (var i = 0; i < n; i++)
        {
            order[i] = i;
            if (i > 0 && parsed[rows[i].File].Time[rows[i].Row] < parsed[rows[i - 1].File].Time[rows[i - 1].Row])
                sorted = false;
        }
        if (!sorted)
        {
            long TimeOf(int i) => parsed[rows[i].File].Time[rows[i].Row];
            Array.Sort(order, (a, b) =>
            {
                var c = TimeOf(a).CompareTo(TimeOf(b));
                return c != 0 ? c : a.CompareTo(b);
            });
        }

        var bars = new Bars(new long[n], new double[n], new double[n], new double[n], new double[n],
            new double[n], new double[n], new double[n]);
        for (var i = 0; i < n; i++)
        {
            var (f, r) = rows[order[i]];
            var file = parsed[f];
            bars.Time[i] = file.Time[r];
            bars.Open[i] = file.Open[r];
            bars.High[i] = file.High[r];
            bars.Low[i] = file.Low[r];
            bars.Close[i] = file.Close[r];
            bars.Volume[i] = file.Volume[r];
            bars.Bid[i] = file.Bid[r];
            bars.Ask[i] = file.Ask[r];
        }
        RequireIncreasing(bars.Time, what);
        return bars;
    }

    /// <summary>
    /// Two candles with the same open time have no defined order, so a replay
    /// of them would not be reproducible. Refuse rather than pick one.
    /// </summary>
    private static void RequireIncreasing(long[] time, string what)
    {
        for (var i = 1; i < time.Length; i++)
            if (time[i] <= time[i - 1])
                throw new FormatException(
                    $"{what}: two candles open at {Timestamp.ToText(time[i])}; their order is ambiguous.");
    }
}
