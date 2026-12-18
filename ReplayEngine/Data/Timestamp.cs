namespace Trader.Replay.Data;

/// <summary>Zone-less timestamps as whole seconds since 1970-01-01.</summary>
public static class Timestamp
{
    public const long SecondsPerDay = 86400;

    /// <summary>Parse "YYYY-MM-DD HH:MM:SS", optionally followed by a fraction of zeros.</summary>
    public static long Parse(ReadOnlySpan<byte> s)
    {
        if (s.Length < 19 || s[4] != '-' || s[7] != '-' || (s[10] != ' ' && s[10] != 'T')
            || s[13] != ':' || s[16] != ':')
            throw Bad(s);
        var year = Digits(s, 0, 4);
        var month = Digits(s, 5, 2);
        var day = Digits(s, 8, 2);
        var hour = Digits(s, 11, 2);
        var minute = Digits(s, 14, 2);
        var second = Digits(s, 17, 2);
        if (month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month)
            || hour > 23 || minute > 59 || second > 59)
            throw Bad(s);
        if (s.Length > 19)
        {
            if (s[19] != '.') throw Bad(s);
            for (var i = 20; i < s.Length; i++)
                if (s[i] != '0')
                    throw new FormatException(
                        $"Sub-second timestamps are not supported: '{System.Text.Encoding.ASCII.GetString(s)}'.");
        }
        return DaysFromCivil(year, month, day) * SecondsPerDay + hour * 3600 + minute * 60 + second;
    }

    /// <summary>"YYYY-MM-DDTHH:MM:SS" into <paramref name="dest"/>; returns the 19 bytes written.</summary>
    public static int Format(long seconds, Span<byte> dest)
    {
        var days = FloorDiv(seconds, SecondsPerDay);
        var rem = (int)(seconds - days * SecondsPerDay);
        CivilFromDays(days, out var y, out var m, out var d);
        Put(dest, 0, y, 4); dest[4] = (byte)'-';
        Put(dest, 5, m, 2); dest[7] = (byte)'-';
        Put(dest, 8, d, 2); dest[10] = (byte)'T';
        Put(dest, 11, rem / 3600, 2); dest[13] = (byte)':';
        Put(dest, 14, rem / 60 % 60, 2); dest[16] = (byte)':';
        Put(dest, 17, rem % 60, 2);
        return 19;
    }

    /// <summary>"YYYY-MM-DD" of the day containing <paramref name="seconds"/>.</summary>
    public static string DateString(long seconds)
    {
        CivilFromDays(FloorDiv(seconds, SecondsPerDay), out var y, out var m, out var d);
        return $"{y:D4}-{m:D2}-{d:D2}";
    }

    public static string ToText(long seconds)
    {
        Span<byte> buffer = stackalloc byte[19];
        Format(seconds, buffer);
        return System.Text.Encoding.ASCII.GetString(buffer);
    }

    public static long FloorDiv(long a, long b)
    {
        var q = a / b;
        return (a % b != 0 && (a < 0) != (b < 0)) ? q - 1 : q;
    }

    private static int Digits(ReadOnlySpan<byte> s, int start, int count)
    {
        var value = 0;
        for (var i = start; i < start + count; i++)
        {
            var c = s[i] - '0';
            if (c is < 0 or > 9) throw Bad(s);
            value = value * 10 + c;
        }
        return value;
    }

    private static void Put(Span<byte> dest, int at, int value, int width)
    {
        for (var i = at + width - 1; i >= at; i--)
        {
            dest[i] = (byte)('0' + value % 10);
            value /= 10;
        }
    }

    private static FormatException Bad(ReadOnlySpan<byte> s) =>
        new($"Not a timestamp of the form 'YYYY-MM-DD HH:MM:SS': '{System.Text.Encoding.ASCII.GetString(s)}'.");

    // Proleptic Gregorian calendar, days relative to 1970-01-01.
    private static long DaysFromCivil(int y, int m, int d)
    {
        y -= m <= 2 ? 1 : 0;
        long era = (y >= 0 ? y : y - 399) / 400;
        var yoe = y - era * 400;
        var doy = (153 * (m + (m > 2 ? -3 : 9)) + 2) / 5 + d - 1;
        var doe = yoe * 365 + yoe / 4 - yoe / 100 + doy;
        return era * 146097 + doe - 719468;
    }

    private static void CivilFromDays(long z, out int y, out int m, out int d)
    {
        z += 719468;
        var era = (z >= 0 ? z : z - 146096) / 146097;
        var doe = z - era * 146097;
        var yoe = (doe - doe / 1460 + doe / 36524 - doe / 146096) / 365;
        var doy = doe - (365 * yoe + yoe / 4 - yoe / 100);
        var mp = (5 * doy + 2) / 153;
        d = (int)(doy - (153 * mp + 2) / 5 + 1);
        m = (int)(mp < 10 ? mp + 3 : mp - 9);
        y = (int)(yoe + era * 400 + (m <= 2 ? 1 : 0));
    }
}
