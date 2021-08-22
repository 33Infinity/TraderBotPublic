using System;

namespace Trader.Utils {
    public static class DecimalUtil {
        public static decimal Zero() => 0;

        public static double ToDouble(this decimal aDecimal) => (double) aDecimal;

        public static string ToTwoDecimalString(this decimal aDecimal) => (Math.Floor(aDecimal * 100) / 100).ToString();
        public static string ToFourDecimalString(this decimal aDecimal) => (Math.Floor(aDecimal * 10000) / 10000).ToString();
    }
}