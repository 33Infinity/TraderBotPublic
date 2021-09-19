namespace Trader.Storage {
    public static class Operators {
        public enum ComparisonOperators {
            Equal,
            NotEqual,
            Like,
            NotLike
        }

        public enum LogicalOperators {
            And,
            Or,
            None
        }

        public static string ComparisonOperatorsString(ComparisonOperators aComparisonOperator) {
            switch (aComparisonOperator) {
                case ComparisonOperators.Equal:
                    return " = ";
                case ComparisonOperators.NotEqual:
                    return " != ";
                case ComparisonOperators.Like:
                    return " like ";
                case ComparisonOperators.NotLike:
                    return " not like ";
            }
            return "";
        }

        public static string LogicalOperatorsString(LogicalOperators aLogicalOperator) {
            switch (aLogicalOperator) {
                case LogicalOperators.And:
                    return " and ";
                case LogicalOperators.Or:
                    return " or ";
            }
            return "";
        }
    }
}