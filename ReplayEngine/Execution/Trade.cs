namespace Trader.Replay.Execution;

public enum ExitReason : byte
{
    Stop,
    Trail,
    Target,
    Signal,
    Gap,
    EndOfRun,
}

/// <summary>
/// One round trip. Prices and pips are kept unrounded, exactly as computed;
/// the ledger writer applies the ledger's rounding.
/// </summary>
public readonly record struct Trade(
    int Direction,
    long EntryTime,
    double EntryPrice,
    long ExitTime,
    double ExitPrice,
    double Pips,
    double Pnl,
    int BarsHeld,
    ExitReason Reason);
