using System.Text.Json;
using System.Text.Json.Serialization;
using Trader.Replay.Execution;

namespace Trader.Replay;

/// <summary>
/// One replay configuration: which candles and strategies, and how fills are
/// simulated. The JSON field names are those of the research backtester's
/// <c>Config</c>, so one file describes a run to both.
/// </summary>
public sealed record RunConfig
{
    public string Name { get; init; } = "";

    /// <summary>
    /// "perday": every session starts flat with fresh indicators and is
    /// flattened at its end. "continuous": one run per pair over all sessions.
    /// </summary>
    public string Mode { get; init; } = "perday";

    /// <summary>Candle length in minutes; 1-minute candles are aggregated to it.</summary>
    public int Timeframe { get; init; } = 1;

    public string StrategySet { get; init; } = "all";

    public double Units { get; init; } = 10000;
    public double? StopPips { get; init; }
    public double? TargetPips { get; init; }
    public double? TrailPips { get; init; }
    public int MinHold { get; init; }
    public int Cooldown { get; init; }
    public double? MaxSpreadPips { get; init; }
    public double? AssumedSpreadPips { get; init; }
    public double? FlatGapHours { get; init; }
    public bool FlattenEod { get; init; } = true;
    public double? StopAtr { get; init; }
    public double? TargetAtr { get; init; }
    public double? TrailAtr { get; init; }
    public int AtrPeriod { get; init; } = 14;
    public double? RiskPerTrade { get; init; }
    public bool GapFills { get; init; }
    public bool QuoteSideExits { get; init; }
    public bool NoEntryBeforeGap { get; init; }

    /// <summary>[start, end) hours UTC in which entries are allowed; null for any hour.</summary>
    public int[]? EntryHours { get; init; }

    [JsonIgnore]
    public bool Continuous => Mode == "continuous";

    [JsonIgnore]
    public ExecutionConfig Execution => new()
    {
        Units = Units,
        StopPips = StopPips,
        TargetPips = TargetPips,
        TrailPips = TrailPips,
        MinHold = MinHold,
        Cooldown = Cooldown,
        MaxSpreadPips = MaxSpreadPips,
        AssumedSpreadPips = AssumedSpreadPips,
        FlatGapHours = FlatGapHours,
        FlattenAtEnd = FlattenEod,
        StopAtr = StopAtr,
        TargetAtr = TargetAtr,
        TrailAtr = TrailAtr,
        AtrPeriod = AtrPeriod,
        RiskPerTrade = RiskPerTrade,
        GapFills = GapFills,
        QuoteSideExits = QuoteSideExits,
        NoEntryBeforeGap = NoEntryBeforeGap,
        EntryHours = EntryHours is null ? null : (EntryHours[0], EntryHours[1]),
    };

    public void Validate()
    {
        if (string.IsNullOrWhiteSpace(Name)) throw new ArgumentException("A configuration needs a name.");
        if (Name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || Name.Contains('/') || Name.Contains('\\'))
            throw new ArgumentException($"Configuration name '{Name}' must be usable as a folder name.");
        if (Mode != "perday" && Mode != "continuous")
            throw new ArgumentException($"{Name}: mode must be 'perday' or 'continuous', not '{Mode}'.");
        if (Timeframe < 1) throw new ArgumentException($"{Name}: timeframe must be at least 1 minute.");
        if (MinHold < 0 || Cooldown < 0) throw new ArgumentException($"{Name}: min_hold and cooldown cannot be negative.");
        foreach (var (field, value) in new[]
                 {
                     ("units", (double?)Units), ("stop_pips", StopPips), ("target_pips", TargetPips),
                     ("trail_pips", TrailPips), ("max_spread_pips", MaxSpreadPips),
                     ("assumed_spread_pips", AssumedSpreadPips), ("flat_gap_hours", FlatGapHours),
                     ("stop_atr", StopAtr), ("target_atr", TargetAtr), ("trail_atr", TrailAtr),
                     ("risk_per_trade", RiskPerTrade),
                 })
            if (value is { } v && !(v >= 0 && double.IsFinite(v)))
                throw new ArgumentException($"{Name}: {field} must be a finite, non-negative number.");
        if (AtrPeriod < 1) throw new ArgumentException($"{Name}: atr_period must be at least 1.");
        if (Execution.HasStopAtr && StopPips is > 0 || Execution.HasTargetAtr && TargetPips is > 0 ||
            Execution.HasTrailAtr && TrailPips is > 0)
            throw new ArgumentException($"{Name}: give a distance in pips or as an ATR multiple, not both.");
        if (Execution.HasRiskSizing && !Execution.HasStop)
            throw new ArgumentException($"{Name}: risk_per_trade needs stop_pips or stop_atr.");
        if (EntryHours is not null && (EntryHours.Length != 2 || EntryHours.Any(h => h is < 0 or > 24) || EntryHours[0] == EntryHours[1]))
            throw new ArgumentException($"{Name}: entry_hours must be two different hours [start, end] between 0 and 24.");
        Strategies.StrategyCatalog.Set(StrategySet);
    }
}

/// <summary>A named list of configurations, as stored in a matrix file.</summary>
public sealed record RunMatrix
{
    public string Description { get; init; } = "";
    public IReadOnlyList<RunConfig> Configs { get; init; } = Array.Empty<RunConfig>();

    public static JsonSerializerOptions JsonOptions { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        WriteIndented = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public static RunMatrix Load(string path)
    {
        var matrix = JsonSerializer.Deserialize<RunMatrix>(File.ReadAllText(path), JsonOptions)
                     ?? throw new FormatException($"{path}: empty matrix.");
        if (matrix.Configs.Count == 0) throw new FormatException($"{path}: no configurations.");
        foreach (var c in matrix.Configs) c.Validate();
        var duplicate = matrix.Configs.GroupBy(c => c.Name).FirstOrDefault(g => g.Count() > 1);
        if (duplicate is not null) throw new FormatException($"{path}: configuration '{duplicate.Key}' appears twice.");
        return matrix;
    }
}
