using System.Runtime.CompilerServices;

namespace Trader.Replay.Numerics;

/// <summary>
/// Ledger rounding: <c>rint(x * 10^d) / 10^d</c>, the multiply-round-divide that
/// <c>round()</c> performs on a NumPy float64.
///
/// This is not the same function as rounding the exact decimal expansion of x
/// (what <c>round()</c> does on a plain Python float, or <c>decimal</c> would
/// do): the product x * 10^d is itself rounded to binary64 first, which moves
/// values sitting just below a tie onto it. 1.115 becomes 1.12 here and 1.11
/// there. The two disagree only near ties, which is exactly where mid-price
/// fills and half-pip levels put ledger values.
/// </summary>
public static class DecimalRound
{
    private static readonly double[] Pow10 =
        { 1e0, 1e1, 1e2, 1e3, 1e4, 1e5, 1e6, 1e7, 1e8, 1e9 };

    /// <summary>Largest magnitude of x * 10^d for which the scaled value fits a long exactly.</summary>
    private const double MaxScaled = 9.0e15;

    [MethodImpl(MethodImplOptions.AggressiveInlining)]
    public static double Round(double value, int digits) =>
        Math.Round(value * Pow10[digits], MidpointRounding.ToEven) / Pow10[digits];

    /// <summary>
    /// The rounded value as an exact count of 10^-d units, plus whether it is
    /// negative. The sign is returned separately because rounding a small
    /// negative number gives -0.0, which prints as "-0.00".
    /// </summary>
    public static long RoundToUnits(double value, int digits, out bool negative)
    {
        var scaled = Math.Round(value * Pow10[digits], MidpointRounding.ToEven);
        if (!(Math.Abs(scaled) <= MaxScaled))
            throw new OverflowException($"Cannot represent {value:R} to {digits} decimal places exactly.");
        negative = double.IsNegative(scaled);
        return (long)Math.Abs(scaled);
    }
}
