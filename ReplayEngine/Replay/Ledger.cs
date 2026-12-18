using System.Security.Cryptography;
using System.Text;
using Trader.Replay.Data;
using Trader.Replay.Execution;
using Trader.Replay.Numerics;

namespace Trader.Replay;

/// <summary>
/// Writes one pair's trades as ledger text and hashes exactly the bytes it
/// writes, so the digest it reports is the SHA-256 of the ledger file.
///
/// A line carries each number twice. The rounded value, in fixed-point
/// decimal, is what a person reads and what totals are computed from. The
/// unrounded value, as the 16 hex digits of its IEEE-754 bit pattern, is what
/// the engine actually computed; two ledgers that agree on those agree to the
/// last bit, not merely to the precision that happens to be printed.
/// </summary>
public sealed class LedgerWriter : IDisposable
{
    public const string Header =
        "session,symbol,strategy,direction,entry_time,entry_price,exit_time,exit_price,pips,pnl," +
        "bars_held,exit_reason,entry_price_bits,exit_price_bits,pips_bits,pnl_bits\n";

    private static readonly byte[][] Reasons =
        new[] { "stop", "trail", "target", "signal", "gap", "eod" }.Select(Encoding.ASCII.GetBytes).ToArray();

    private static readonly byte[] Long = Encoding.ASCII.GetBytes("long");
    private static readonly byte[] Short = Encoding.ASCII.GetBytes("short");

    private readonly IncrementalHash _hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
    private readonly Stream? _file;
    private readonly byte[] _buffer = new byte[1 << 16];
    private int _used;

    public LedgerWriter(string? path)
    {
        if (path is not null)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
            _file = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None, 1 << 16);
        }
        Put(Encoding.ASCII.GetBytes(Header));
    }

    public long Trades { get; private set; }

    /// <summary>Sum of the rounded pips, in hundredths of a pip. Exact, so it does not depend on order.</summary>
    public long PipHundredths { get; private set; }

    public void Write(ReadOnlySpan<byte> session, ReadOnlySpan<byte> symbol, ReadOnlySpan<byte> strategy,
        in Trade trade, StrategyTotals totals)
    {
        if (_used > _buffer.Length - 512) Flush();
        var b = _buffer.AsSpan();
        var at = _used;

        if (session.IsEmpty)
        {
            // A continuous run files each trade under the day it was entered.
            at += Timestamp.Format(trade.EntryTime, b[at..]);
            at -= 9;    // keep "YYYY-MM-DD"
        }
        else
        {
            session.CopyTo(b[at..]); at += session.Length;
        }
        b[at++] = (byte)',';
        symbol.CopyTo(b[at..]); at += symbol.Length; b[at++] = (byte)',';
        strategy.CopyTo(b[at..]); at += strategy.Length; b[at++] = (byte)',';
        var direction = trade.Direction == 1 ? Long : Short;
        direction.CopyTo(b[at..]); at += direction.Length; b[at++] = (byte)',';
        at += Timestamp.Format(trade.EntryTime, b[at..]); b[at++] = (byte)',';
        at += Fixed(b[at..], trade.EntryPrice, 6, out _, out _); b[at++] = (byte)',';
        at += Timestamp.Format(trade.ExitTime, b[at..]); b[at++] = (byte)',';
        at += Fixed(b[at..], trade.ExitPrice, 6, out _, out _); b[at++] = (byte)',';
        at += Fixed(b[at..], trade.Pips, 2, out var pipUnits, out var pipsNegative); b[at++] = (byte)',';
        at += Fixed(b[at..], trade.Pnl, 4, out var pnlUnits, out var pnlNegative); b[at++] = (byte)',';
        at += Integer(b[at..], trade.BarsHeld); b[at++] = (byte)',';
        var reason = Reasons[(int)trade.Reason];
        reason.CopyTo(b[at..]); at += reason.Length; b[at++] = (byte)',';
        at += Bits(b[at..], trade.EntryPrice); b[at++] = (byte)',';
        at += Bits(b[at..], trade.ExitPrice); b[at++] = (byte)',';
        at += Bits(b[at..], trade.Pips); b[at++] = (byte)',';
        at += Bits(b[at..], trade.Pnl); b[at++] = (byte)'\n';
        _used = at;

        Trades++;
        var signedPips = pipsNegative ? -pipUnits : pipUnits;
        PipHundredths += signedPips;
        totals.Trades++;
        totals.PipHundredths += signedPips;
        if (pnlUnits > 0 && !pnlNegative) totals.Wins++;
    }

    /// <summary>Finish the ledger and return the SHA-256 of everything written.</summary>
    public byte[] Complete()
    {
        Flush();
        _file?.Flush();
        return _hash.GetHashAndReset();
    }

    public void Dispose()
    {
        _file?.Dispose();
        _hash.Dispose();
    }

    private void Put(ReadOnlySpan<byte> bytes)
    {
        if (_used + bytes.Length > _buffer.Length) Flush();
        bytes.CopyTo(_buffer.AsSpan(_used));
        _used += bytes.Length;
    }

    private void Flush()
    {
        if (_used == 0) return;
        _hash.AppendData(_buffer, 0, _used);
        _file?.Write(_buffer, 0, _used);
        _used = 0;
    }

    /// <summary>The value rounded to <paramref name="digits"/> places, as "-12.345600".</summary>
    private static int Fixed(Span<byte> dest, double value, int digits, out long units, out bool negative)
    {
        units = DecimalRound.RoundToUnits(value, digits, out negative);
        Span<byte> reversed = stackalloc byte[32];
        var n = 0;
        var rest = units;
        for (var i = 0; i < digits; i++)
        {
            reversed[n++] = (byte)('0' + rest % 10);
            rest /= 10;
        }
        reversed[n++] = (byte)'.';
        do
        {
            reversed[n++] = (byte)('0' + rest % 10);
            rest /= 10;
        } while (rest != 0);
        if (negative) reversed[n++] = (byte)'-';
        for (var i = 0; i < n; i++) dest[i] = reversed[n - 1 - i];
        return n;
    }

    private static int Integer(Span<byte> dest, int value)
    {
        System.Buffers.Text.Utf8Formatter.TryFormat(value, dest, out var written);
        return written;
    }

    private static int Bits(Span<byte> dest, double value)
    {
        const string hex = "0123456789abcdef";
        var bits = BitConverter.DoubleToUInt64Bits(value);
        for (var i = 15; i >= 0; i--)
        {
            dest[i] = (byte)hex[(int)(bits & 0xF)];
            bits >>= 4;
        }
        return 16;
    }
}

/// <summary>Exact per-strategy totals: counts and integer hundredths of a pip.</summary>
public sealed class StrategyTotals
{
    public long Trades;
    public long Wins;
    public long PipHundredths;

    public void Add(StrategyTotals other)
    {
        Trades += other.Trades;
        Wins += other.Wins;
        PipHundredths += other.PipHundredths;
    }
}
