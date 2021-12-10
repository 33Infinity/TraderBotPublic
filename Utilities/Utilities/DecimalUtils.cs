namespace Utilities {
    public static class DecimalUtils {
        public static int ToInteger(this decimal aDecimal) => (int)aDecimal;
        public static double ToDecimal(this decimal aDecimal) => (double)aDecimal;
    }
}
