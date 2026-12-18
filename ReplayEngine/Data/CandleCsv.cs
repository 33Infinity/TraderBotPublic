using System.Security.Cryptography;
using System.Text;
using Trader.Replay.Numerics;

namespace Trader.Replay.Data;

/// <summary>One candle file, parsed into columns.</summary>
internal sealed class CandleFile
{
    public string Name = "";
    public string Session = "";
    public string Sha256Hex = "";
    public int Count;
    public bool HasRowId;
    public long[] RowId = Array.Empty<long>();
    public int[] Symbol = Array.Empty<int>();
    public List<string> Symbols = new();
    public long[] Time = Array.Empty<long>();
    public double[] Open = Array.Empty<double>();
    public double[] High = Array.Empty<double>();
    public double[] Low = Array.Empty<double>();
    public double[] Close = Array.Empty<double>();
    public double[] Volume = Array.Empty<double>();
    public double[] Bid = Array.Empty<double>();
    public double[] Ask = Array.Empty<double>();
}

/// <summary>
/// Reader for the candle CSV layout the collectors write (the Candlestick
/// table's columns). Columns are located by header name; values are plain
/// comma-separated fields without quoting.
///
/// The reader is strict: a row it cannot interpret is an error, never a
/// silently skipped or guessed value, because a replay that quietly drops a
/// bar is no longer a replay of the recorded data.
/// </summary>
internal static class CandleCsv
{
    private static readonly string[] Required =
        { "Symbol", "DateTimeOpen", "Opening", "Closing", "Low", "High", "Volume", "Bid", "Ask" };

    public static CandleFile Read(string path)
    {
        var bytes = File.ReadAllBytes(path);
        var file = new CandleFile
        {
            Name = Path.GetFileName(path),
            Sha256Hex = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant(),
        };
        try
        {
            Parse(bytes, file);
        }
        catch (FormatException e)
        {
            throw new FormatException($"{path}: {e.Message}", e);
        }
        return file;
    }

    private static void Parse(ReadOnlySpan<byte> data, CandleFile file)
    {
        if (data.Length >= 3 && data[0] == 0xEF && data[1] == 0xBB && data[2] == 0xBF) data = data[3..];

        var headerEnd = data.IndexOf((byte)'\n');
        var header = headerEnd < 0 ? data : data[..headerEnd];
        var names = Encoding.UTF8.GetString(TrimCr(header)).Split(',');
        var columnCount = names.Length;

        Span<int> wanted = stackalloc int[Required.Length];
        for (var i = 0; i < Required.Length; i++)
        {
            wanted[i] = Array.IndexOf(names, Required[i]);
            if (wanted[i] < 0) throw new FormatException($"missing column '{Required[i]}'.");
        }
        var rowIdColumn = Array.IndexOf(names, "RowId");
        file.HasRowId = rowIdColumn >= 0;

        var body = headerEnd < 0 ? ReadOnlySpan<byte>.Empty : data[(headerEnd + 1)..];
        var capacity = body.Count((byte)'\n') + 1;
        file.RowId = new long[file.HasRowId ? capacity : 0];
        file.Symbol = new int[capacity];
        file.Time = new long[capacity];
        file.Open = new double[capacity]; file.High = new double[capacity];
        file.Low = new double[capacity]; file.Close = new double[capacity];
        file.Volume = new double[capacity]; file.Bid = new double[capacity];
        file.Ask = new double[capacity];

        Span<int> starts = columnCount <= 64 ? stackalloc int[columnCount + 1] : new int[columnCount + 1];
        var symbolIndex = new Dictionary<string, int>(StringComparer.Ordinal);
        ReadOnlySpan<byte> lastSymbol = default;
        var lastSymbolId = -1;
        var earliest = long.MaxValue;
        var row = 0;
        var lineNumber = 1;

        while (!body.IsEmpty)
        {
            lineNumber++;
            var newline = body.IndexOf((byte)'\n');
            var line = TrimCr(newline < 0 ? body : body[..newline]);
            body = newline < 0 ? ReadOnlySpan<byte>.Empty : body[(newline + 1)..];
            if (line.IsEmpty) continue;

            try
            {
                var fields = 0;
                starts[0] = 0;
                for (var i = 0; i < line.Length; i++)
                {
                    var c = line[i];
                    if (c == (byte)',')
                    {
                        if (++fields >= columnCount) throw new FormatException("more fields than the header.");
                        starts[fields] = i + 1;
                    }
                    else if (c == (byte)'"')
                    {
                        throw new FormatException("quoted fields are not supported.");
                    }
                }
                if (fields != columnCount - 1) throw new FormatException("fewer fields than the header.");
                starts[columnCount] = line.Length + 1;

                var symbol = Field(line, starts, wanted[0]);
                if (lastSymbolId < 0 || !symbol.SequenceEqual(lastSymbol))
                {
                    var text = Encoding.UTF8.GetString(symbol);
                    if (text.Length == 0) throw new FormatException("empty Symbol.");
                    if (!symbolIndex.TryGetValue(text, out lastSymbolId))
                    {
                        lastSymbolId = file.Symbols.Count;
                        file.Symbols.Add(text);
                        symbolIndex.Add(text, lastSymbolId);
                    }
                    lastSymbol = symbol;
                }
                file.Symbol[row] = lastSymbolId;

                var time = Timestamp.Parse(Field(line, starts, wanted[1]));
                file.Time[row] = time;
                if (time < earliest) earliest = time;
                file.Open[row] = Price(line, starts, wanted[2]);
                file.Close[row] = Price(line, starts, wanted[3]);
                file.Low[row] = Price(line, starts, wanted[4]);
                file.High[row] = Price(line, starts, wanted[5]);
                file.Volume[row] = Price(line, starts, wanted[6]);
                file.Bid[row] = Price(line, starts, wanted[7]);
                file.Ask[row] = Price(line, starts, wanted[8]);
                if (file.HasRowId) file.RowId[row] = Integer(Field(line, starts, rowIdColumn));
                row++;
            }
            catch (FormatException e)
            {
                throw new FormatException($"line {lineNumber}: {e.Message}", e);
            }
        }

        if (row == 0) throw new FormatException("no candles.");
        file.Count = row;
        // A file is one session, named after the earliest day it contains.
        file.Session = Timestamp.DateString(earliest);
    }

    private static ReadOnlySpan<byte> TrimCr(ReadOnlySpan<byte> line) =>
        line.Length > 0 && line[^1] == (byte)'\r' ? line[..^1] : line;

    private static ReadOnlySpan<byte> Field(ReadOnlySpan<byte> line, scoped ReadOnlySpan<int> starts, int column) =>
        line.Slice(starts[column], starts[column + 1] - 1 - starts[column]);

    private static double Price(ReadOnlySpan<byte> line, scoped ReadOnlySpan<int> starts, int column)
    {
        var value = DecimalParser.Parse(Field(line, starts, column));
        if (!double.IsFinite(value)) throw new FormatException("non-finite number.");
        return value;
    }

    private static long Integer(ReadOnlySpan<byte> text)
    {
        if (!System.Buffers.Text.Utf8Parser.TryParse(text, out long value, out var used) || used != text.Length)
            throw new FormatException($"RowId is not an integer: '{Encoding.ASCII.GetString(text)}'.");
        return value;
    }
}
