namespace Trader.Replay.Numerics;

/// <summary>
/// Correctly rounded parsing of plain decimal numbers ("1.172350", "-0.5").
///
/// When the digits form an integer below 2^53 and there are at most 22 of them
/// after the point, both that integer and the power of ten are exact in
/// binary64, so one IEEE division gives the correctly rounded result. Anything
/// else (exponents, more digits) is handed to <see cref="double.Parse(string)"/>,
/// which is correctly rounded in .NET Core 3.0 and later.
/// </summary>
public static class DecimalParser
{
    private static readonly double[] Pow10 =
    {
        1e0, 1e1, 1e2, 1e3, 1e4, 1e5, 1e6, 1e7, 1e8, 1e9, 1e10, 1e11,
        1e12, 1e13, 1e14, 1e15, 1e16, 1e17, 1e18, 1e19, 1e20, 1e21, 1e22,
    };

    private const long MaxExactMantissa = 1L << 53;

    public static double Parse(ReadOnlySpan<byte> text)
    {
        var i = 0;
        var negative = false;
        if (text.Length > 0 && (text[0] == (byte)'-' || text[0] == (byte)'+'))
        {
            negative = text[0] == (byte)'-';
            i = 1;
        }

        long mantissa = 0;
        var digits = 0;
        var fractionDigits = 0;
        var seenPoint = false;
        var exact = true;
        for (; i < text.Length; i++)
        {
            var c = text[i];
            if (c == (byte)'.' && !seenPoint)
            {
                seenPoint = true;
            }
            else if (c >= (byte)'0' && c <= (byte)'9')
            {
                if (mantissa >= MaxExactMantissa / 10) exact = false;
                else mantissa = mantissa * 10 + (c - (byte)'0');
                digits++;
                if (seenPoint) fractionDigits++;
            }
            else
            {
                exact = false;   // exponent, inf, nan, stray characters
                break;
            }
        }

        if (exact && digits > 0 && fractionDigits < Pow10.Length)
        {
            var value = mantissa / Pow10[fractionDigits];
            return negative ? -value : value;
        }
        return ParseSlow(text);
    }

    private static double ParseSlow(ReadOnlySpan<byte> text)
    {
        var s = System.Text.Encoding.ASCII.GetString(text).Trim();
        if (double.TryParse(s, System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var value))
            return value;
        throw new FormatException($"Not a number: '{s}'.");
    }
}
