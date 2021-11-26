namespace DataAccessObjects {
    public class QueryResult {
        public List<KeyValuePair<string, string>> ColumnValuePairs { get; set; } = new List<KeyValuePair<string, string>>();

        public static QueryResult New(List<KeyValuePair<string, string>> someColumnValuePairs) => new QueryResult(someColumnValuePairs);

        private QueryResult(List<KeyValuePair<string, string>> someColumnValuePairs) => ColumnValuePairs = someColumnValuePairs;
    }
}
