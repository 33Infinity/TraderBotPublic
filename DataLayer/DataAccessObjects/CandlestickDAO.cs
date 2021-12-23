using DataTransfterObjects;

namespace DataAccessObjects {
    public class CandlestickDAO : DataAccessObject {
        public List<CandlestickTO> GetByExchangeSymbolGetByExchangeSymbol(string anExchange, string aSymbol, string aDateTimeOpen) {
            var candlestickTOs = new List<CandlestickTO>();
            var parameters = new List<Parameter>();
            parameters.Add(Parameter.New(nameof(CandlestickTO.Exchange), anExchange));
            parameters.Add(Parameter.New(nameof(CandlestickTO.Symbol), aSymbol));
            parameters.Add(Parameter.New(nameof(CandlestickTO.DateTimeOpen), aDateTimeOpen));
            string sql = $"SELECT * from {CandlestickTO.TABLENAME} where {nameof(CandlestickTO.Exchange)} = @{nameof(CandlestickTO.Exchange)} " + 
                $"AND {nameof(CandlestickTO.Symbol)} = @{nameof(CandlestickTO.Symbol)} " +
                $"AND {nameof(CandlestickTO.DateTimeOpen)} >= @{nameof(CandlestickTO.DateTimeOpen)} " +
                $"ORDER BY {nameof(CandlestickTO.Exchange)}, {nameof(CandlestickTO.Symbol)}, {nameof(CandlestickTO.DateTimeOpen)} ASC";
            var queryResults = Select(sql, parameters);
            foreach (var result in queryResults) {
                candlestickTOs.Add(CandlestickTO.New(result.ColumnValuePairs));
            }
            return candlestickTOs;
        }

        public CandlestickTO GetByExchangeSymbolDateTimeOpen(string anExchange, string aSymbol, string aDateTimeOpen) {
            var candlestickTOs = new List<CandlestickTO>();
            var parameters = new List<Parameter>();
            parameters.Add(Parameter.New(nameof(CandlestickTO.Exchange), anExchange));
            parameters.Add(Parameter.New(nameof(CandlestickTO.Symbol), aSymbol));
            parameters.Add(Parameter.New(nameof(CandlestickTO.DateTimeOpen), aDateTimeOpen));
            string sql = $"SELECT * from {CandlestickTO.TABLENAME} where {nameof(CandlestickTO.Exchange)} = @{nameof(CandlestickTO.Exchange)} " +
                $" AND {nameof(CandlestickTO.Symbol)} = @{nameof(CandlestickTO.Symbol)}" +
                $" AND {nameof(CandlestickTO.DateTimeOpen)} = @{nameof(CandlestickTO.DateTimeOpen)}";
            var queryResults = Select(sql, parameters);
            foreach (var result in queryResults) {
                candlestickTOs.Add(CandlestickTO.New(result.ColumnValuePairs));
            }
            return candlestickTOs.Count > 0 ? candlestickTOs[0] : null;
        }

        public List<CandlestickTO> GetPriorToDateByExchange(string anExchange, DateTime aDateTime) {
            var candlestickTOs = new List<CandlestickTO>();
            var parameters = new List<Parameter>();
            parameters.Add(Parameter.New(nameof(CandlestickTO.Exchange), anExchange));
            parameters.Add(Parameter.New(nameof(CandlestickTO.DateTimeOpen), aDateTime));
            string sql = $"SELECT * from {CandlestickTO.TABLENAME} where {nameof(CandlestickTO.Exchange)} = @{nameof(CandlestickTO.Exchange)} " +
                $" AND {nameof(CandlestickTO.DateTimeOpen)} <= @{nameof(CandlestickTO.DateTimeOpen)}";
            var queryResults = Select(sql, parameters);
            foreach (var result in queryResults) {
                candlestickTOs.Add(CandlestickTO.New(result.ColumnValuePairs));
            }
            return candlestickTOs;
        }
    }
}
