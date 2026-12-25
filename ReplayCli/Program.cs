using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Trader.Replay;
using Trader.Replay.Data;

namespace Trader.Replay.Cli;

public static class Program
{
    private const string Usage = """
        replay - deterministic replay and fill simulation over recorded candles

        usage:
          replay run         --data DIR --matrix FILE [--config NAME]... [--ledger-dir DIR] [--threads N] [--json FILE]
          replay verify      --data DIR --matrix FILE --golden FILE [--budget-seconds S] [--threads N]
          replay determinism --data DIR --matrix FILE [--threads N]
          replay dump        --data DIR --out DIR [--mode perday|continuous] [--timeframe N] [--strategy-set NAME]
          replay synth       --out DIR [--sessions N] [--seed N]
          replay selfcheck   --matrix FILE --golden FILE [--budget-seconds S] [--threads N]

          run          replay every configuration of the matrix; print trades and ledger fingerprints
          verify       replay, then compare every pair's ledger digest with the golden file written by the
                       reference backtester; exit 0 only if nothing differs (and the time budget is met)
          determinism  replay with 1 thread, all threads, and the input files listed in reverse order;
                       exit 0 only if every ledger digest is identical across the runs
          dump         write candles, indicator values and desired positions for bit-level comparison
          synth        write the synthetic candle dataset (the same bytes on every machine)
          selfcheck    verify without recorded candles: write the synthetic dataset to a temporary
                       folder, then compare every ledger with the reference digests recorded for it
        """;

    public static int Main(string[] args)
    {
        CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
        try
        {
            if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
            {
                Console.WriteLine(Usage);
                return args.Length == 0 ? 2 : 0;
            }
            var options = new Arguments(args.Skip(1).ToArray());
            return args[0] switch
            {
                "run" => Run(options),
                "verify" => Verify(options),
                "determinism" => Determinism(options),
                "dump" => Dump(options),
                "synth" => Synth(options),
                "selfcheck" => SelfCheck(options),
                _ => Fail($"unknown command '{args[0]}'"),
            };
        }
        catch (Exception e) when (e is ArgumentException or FormatException or IOException or JsonException)
        {
            return Fail(e.Message);
        }
    }

    private static int Fail(string message)
    {
        Console.Error.WriteLine($"replay: {message}");
        return 2;
    }

    private static (DataSet Data, double Seconds) Load(Arguments a)
    {
        var clock = Stopwatch.StartNew();
        var data = DataSet.Load(a.Required("data"), a.Optional("day"), a.Int("threads", 0));
        return (data, clock.Elapsed.TotalSeconds);
    }

    private static IReadOnlyList<RunConfig> Configs(Arguments a)
    {
        var matrix = RunMatrix.Load(a.Required("matrix"));
        var wanted = a.All("config");
        if (wanted.Count == 0) return matrix.Configs;
        var unknown = wanted.Where(w => matrix.Configs.All(c => c.Name != w)).ToList();
        if (unknown.Count > 0) throw new ArgumentException($"no such configuration: {string.Join(", ", unknown)}");
        return matrix.Configs.Where(c => wanted.Contains(c.Name)).ToArray();
    }

    private static void PrintDataSet(DataSet data, double seconds) =>
        Console.WriteLine(
            $"dataset   {data.Symbols.Count} pairs, {data.Sessions.Count} sessions " +
            $"({data.Sessions[0]} to {data.Sessions[^1]}), {data.BarCount:N0} candles in {data.FileCount} files, " +
            $"loaded in {seconds:F2} s\n          sha256 {data.Fingerprint}");

    private static void PrintReport(ReplayReport report)
    {
        Console.WriteLine();
        Console.WriteLine($"{"configuration",-26}{"trades",12}{"total pips",16}  ledger fingerprint");
        foreach (var c in report.Configs)
            Console.WriteLine($"{c.Config.Name,-26}{c.Trades,12:N0}{c.PipHundredths / 100.0,16:N2}  {c.Fingerprint}");
        Console.WriteLine();
        Console.WriteLine(
            $"replayed  {report.Configs.Sum(c => c.Trades):N0} trades from {report.FillSteps:N0} fill-simulator steps " +
            $"({report.StrategyBarSteps:N0} strategy evaluations) in {report.Seconds:F2} s on {report.Threads} threads");
    }

    private static int Run(Arguments a)
    {
        var (data, loadSeconds) = Load(a);
        PrintDataSet(data, loadSeconds);
        var report = ReplayRunner.Run(data, Configs(a),
            new ReplayOptions { Threads = a.Int("threads", 0), LedgerDirectory = a.Optional("ledger-dir") });
        PrintReport(report);

        if (a.Optional("json") is { } path)
        {
            var document = new
            {
                dataset = new
                {
                    fingerprint = data.Fingerprint, files = data.FileCount, bars = data.BarCount,
                    symbols = data.Symbols, sessions = data.Sessions.Count,
                },
                timing = new { load_seconds = loadSeconds, replay_seconds = report.Seconds, threads = report.Threads },
                configs = report.Configs.ToDictionary(c => c.Config.Name, c => new
                {
                    trades = c.Trades,
                    fingerprint = c.Fingerprint,
                    total_pips = c.PipHundredths / 100.0,
                    symbols = c.Symbols.ToDictionary(s => s.Symbol, s => new { trades = s.Trades, digest = s.Digest }),
                    strategies = c.Strategies.ToDictionary(s => s.Strategy,
                        s => new { trades = s.Trades, wins = s.Wins, total_pips = s.PipHundredths / 100.0 }),
                }),
            };
            File.WriteAllText(path, JsonSerializer.Serialize(document, new JsonSerializerOptions { WriteIndented = true }));
        }
        return 0;
    }

    private static int Verify(Arguments a)
    {
        var total = Stopwatch.StartNew();
        var (data, loadSeconds) = Load(a);
        PrintDataSet(data, loadSeconds);

        using var golden = JsonDocument.Parse(File.ReadAllText(a.Required("golden")));
        var root = golden.RootElement;
        var expectedData = root.GetProperty("dataset").GetProperty("fingerprint").GetString();
        if (expectedData != data.Fingerprint)
            return Fail($"the golden file was written for a different dataset (sha256 {expectedData}).");

        var goldenConfigs = root.GetProperty("configs");
        var configs = Configs(a);
        var missing = configs.Where(c => !goldenConfigs.TryGetProperty(c.Name, out _)).Select(c => c.Name).ToList();
        if (missing.Count > 0) return Fail($"not in the golden file: {string.Join(", ", missing)}");

        var report = ReplayRunner.Run(data, configs, new ReplayOptions { Threads = a.Int("threads", 0) });
        total.Stop();

        long trades = 0, mismatchedLedgers = 0, ledgers = 0;
        Console.WriteLine();
        Console.WriteLine($"{"configuration",-26}{"trades",12}{"reference",12}  {"pair ledgers",-14}fingerprint");
        foreach (var c in report.Configs)
        {
            var expected = goldenConfigs.GetProperty(c.Config.Name);
            var expectedSymbols = expected.GetProperty("symbols");
            var bad = 0;
            foreach (var s in c.Symbols)
            {
                ledgers++;
                var ok = expectedSymbols.TryGetProperty(s.Symbol, out var e)
                         && e.GetProperty("digest").GetString() == s.Digest
                         && e.GetProperty("trades").GetInt64() == s.Trades;
                if (!ok) bad++;
            }
            if (expectedSymbols.EnumerateObject().Count() != c.Symbols.Count) bad++;
            var same = bad == 0 && expected.GetProperty("fingerprint").GetString() == c.Fingerprint;
            mismatchedLedgers += bad;
            trades += c.Trades;
            Console.WriteLine(
                $"{c.Config.Name,-26}{c.Trades,12:N0}{expected.GetProperty("trades").GetInt64(),12:N0}  " +
                $"{c.Symbols.Count - bad + "/" + c.Symbols.Count + " equal",-14}{(same ? "match" : "MISMATCH")}");
        }

        Console.WriteLine();
        Console.WriteLine(
            $"replayed  {trades:N0} trades from {report.FillSteps:N0} fill-simulator steps in {report.Seconds:F2} s " +
            $"on {report.Threads} threads (load {loadSeconds:F2} s, total {total.Elapsed.TotalSeconds:F2} s)");

        var passed = mismatchedLedgers == 0;
        Console.WriteLine(passed
            ? $"PARITY    {ledgers} of {ledgers} pair ledgers byte-identical to the reference: 0 mismatched trades in {trades:N0}"
            : $"PARITY    FAILED: {mismatchedLedgers} of {ledgers} pair ledgers differ from the reference");

        if (a.Optional("budget-seconds") is { } budgetText)
        {
            var budget = double.Parse(budgetText, CultureInfo.InvariantCulture);
            var within = total.Elapsed.TotalSeconds <= budget;
            Console.WriteLine($"BUDGET    {total.Elapsed.TotalSeconds:F2} s of {budget:F0} s allowed: {(within ? "met" : "EXCEEDED")}");
            passed &= within;
        }
        return passed ? 0 : 1;
    }

    private static int Determinism(Arguments a)
    {
        var path = a.Required("data");
        var configs = Configs(a);
        var all = a.Int("threads", 0) > 0 ? a.Int("threads", 0) : Environment.ProcessorCount;
        var files = DataSet.ResolveFiles(path);
        var variants = new (string Name, Func<DataSet> Load, int Threads)[]
        {
            ("1 thread", () => DataSet.Load(files, threads: 1), 1),
            ($"{all} threads", () => DataSet.Load(files, threads: all), all),
            ($"{all} threads, files listed in reverse", () => DataSet.Load(files.Reverse(), threads: all), all),
            ($"{all} threads, again", () => DataSet.Load(files, threads: all), all),
        };

        string[]? baseline = null;
        var identical = true;
        foreach (var (name, load, threads) in variants)
        {
            var data = load();
            var report = ReplayRunner.Run(data, configs, new ReplayOptions { Threads = threads });
            var digests = report.Configs
                .SelectMany(c => c.Symbols.Select(s => $"{c.Config.Name}/{s.Symbol}/{s.Trades}/{s.Digest}"))
                .Prepend(data.Fingerprint).ToArray();
            baseline ??= digests;
            var same = digests.SequenceEqual(baseline);
            identical &= same;
            Console.WriteLine($"{name,-44}{report.Seconds,8:F2} s  {digests.Length - 1} ledgers  {(same ? "identical" : "DIFFERENT")}");
        }
        Console.WriteLine(identical
            ? "DETERMINISM every ledger digest identical across all runs"
            : "DETERMINISM FAILED");
        return identical ? 0 : 1;
    }

    private static int Dump(Arguments a)
    {
        var (data, _) = Load(a);
        SignalDump.Write(data, a.Optional("mode") == "continuous", a.Int("timeframe", 1),
            a.Optional("strategy-set") ?? "all", a.Required("out"), a.Int("threads", 0));
        return 0;
    }

    private static int Synth(Arguments a)
    {
        var clock = Stopwatch.StartNew();
        var folder = a.Required("out");
        var bars = SyntheticData.Write(folder, a.Int("sessions", SyntheticData.DefaultSessions),
            a.Optional("seed") is { } s ? ulong.Parse(s, CultureInfo.InvariantCulture) : SyntheticData.DefaultSeed);
        Console.WriteLine($"synthetic {bars:N0} candles written to {folder} in {clock.Elapsed.TotalSeconds:F2} s");
        return 0;
    }

    private static int SelfCheck(Arguments a)
    {
        var folder = Path.Combine(Path.GetTempPath(), "replay-synthetic-" + Guid.NewGuid().ToString("N"));
        try
        {
            var clock = Stopwatch.StartNew();
            var bars = SyntheticData.Write(folder);
            Console.WriteLine($"synthetic {bars:N0} candles generated in {clock.Elapsed.TotalSeconds:F2} s (random walk, not market data)");
            return Verify(a.With("data", folder));
        }
        finally
        {
            if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
        }
    }

    /// <summary>Minimal "--name value" parser; a name may repeat.</summary>
    private sealed class Arguments
    {
        private readonly Dictionary<string, List<string>> _values = new();

        public Arguments(string[] args)
        {
            for (var i = 0; i < args.Length; i += 2)
            {
                if (!args[i].StartsWith("--", StringComparison.Ordinal) || i + 1 >= args.Length)
                    throw new ArgumentException($"expected '--name value', got '{args[i]}'");
                var name = args[i][2..];
                if (!_values.TryGetValue(name, out var list)) _values[name] = list = new List<string>();
                list.Add(args[i + 1]);
            }
        }

        public Arguments With(string name, string value)
        {
            _values[name] = new List<string> { value };
            return this;
        }

        public string Required(string name) =>
            Optional(name) ?? throw new ArgumentException($"--{name} is required");

        public string? Optional(string name) => _values.TryGetValue(name, out var v) ? v[^1] : null;

        public IReadOnlyList<string> All(string name) =>
            _values.TryGetValue(name, out var v) ? v : Array.Empty<string>();

        public int Int(string name, int fallback) =>
            Optional(name) is { } v ? int.Parse(v, CultureInfo.InvariantCulture) : fallback;
    }
}
