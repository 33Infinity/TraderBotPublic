namespace Trader.Utils {
    public static class DecimalUtil {
        public static decimal Zero() => 0;

        public static double ToDouble(this decimal aDecimal) => (double) aDecimal;
    }
}