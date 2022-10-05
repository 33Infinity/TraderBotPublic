using DataTransfterObjects;
using Utilities;

namespace DataAccessObjects {
    public class AuthDAO : DataAccessObject {

        public AuthTO? GetByExchangeUsername(string anExchange, string aUsername) {
            var parameters = new List<Parameter>();
            parameters.Add(Parameter.New(nameof(AuthTO.Exchange), anExchange));
            parameters.Add(Parameter.New(nameof(AuthTO.Username), aUsername));
            string sql = $"SELECT * from {AuthTO.TABLENAME} where {nameof(AuthTO.Exchange)} = @{nameof(AuthTO.Exchange)}" +
                $" AND {nameof(AuthTO.Username)} = @{nameof(AuthTO.Username)}";
            var queryResults = Select(sql, parameters);
            if (queryResults.Count == 0) return null;
            var rowId = queryResults[0].ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(AuthTO.RowId)).Value.ToInteger();
            var dateTimeInsert = queryResults[0].ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(AuthTO.DateTimeInsert)).Value.ToDatetime();
            var apiKey = queryResults[0].ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(AuthTO.ApiKey)).Value;
            var apiSecret = queryResults[0].ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(AuthTO.ApiSecret)).Value;
            var memo = queryResults[0].ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(AuthTO.Memo)).Value;
            var symbol = queryResults[0].ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(AuthTO.Symbol)).Value;
            var accessToken = queryResults[0].ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(AuthTO.AccessToken)).Value;
            var refreshToken = queryResults[0].ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(AuthTO.RefreshToken)).Value;
            return AuthTO.New(rowId, dateTimeInsert, anExchange, aUsername, apiKey, apiSecret, memo, symbol, accessToken, refreshToken);
        }
    }
}
