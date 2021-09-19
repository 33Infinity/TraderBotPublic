namespace Trader.Storage {
    public class Clause {
        private string Left { get; }
        private string Right { get; }

        private Operators.ComparisonOperators ComparisonOperator { get; }
        private Operators.LogicalOperators LogicalOperator { get; }

        private Clause(string aLeft, string aRight, Operators.ComparisonOperators aComparisonOperator, Operators.LogicalOperators aLogicalOperator) {
            Left = aLeft;
            Right = aRight;
            ComparisonOperator = aComparisonOperator;
            LogicalOperator = aLogicalOperator;
        }

        public static Clause New(string aLeft, string aRight, Operators.ComparisonOperators aComparisonOperator, Operators.LogicalOperators aLogicalOperator = Operators.LogicalOperators.None) => new Clause(aLeft, EscapeSql(aRight), aComparisonOperator, aLogicalOperator);

        private static string EscapeSql(string aSqlString) => aSqlString.Replace("'", "''");

        public override string ToString() => string.Concat(Left, Operators.ComparisonOperatorsString(ComparisonOperator), "'", Right, "'", Operators.LogicalOperatorsString(LogicalOperator));
    }
}