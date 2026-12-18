using DataTransfterObjects;

namespace DataAccessObjects {
    public class CandlestickDAO : DataAccessObject {

        public List<CandlestickTO> GetTopX(int anX) {
            string query = @"
                WITH RankedCandles AS (
                    SELECT 
                        [RowId],
                        [DateTimeInsert],
                        [Exchange],
                        [Symbol],
                        [DateTimeOpen],
                        [DateTimeClose],
                        [Opening],
                        [Closing],
                        [Low],
                        [High],
                        [Volume],
                        [Bid],
                        [Ask],
                        [NumberOfTrades],
                        [TakerBuyBaseAssetVolume],
                        ROW_NUMBER() OVER (PARTITION BY Symbol ORDER BY DateTimeOpen desc) AS RowNum
                    FROM [Candlestick]
                )
                SELECT *
                FROM RankedCandles " +
                $"WHERE RowNum <= {anX} ORDER BY Symbol, DateTimeOpen desc;";

            var candlestickTOs = new List<CandlestickTO>();
            var queryResults = Select(query, new List<Parameter>());
            foreach (var result in queryResults) {
                candlestickTOs.Add(CandlestickTO.New(result.ColumnValuePairs));
            }
            return candlestickTOs;
        }

        public List<CandlestickTO> GetTopX(int anX, string aSymbol) {
            var where = string.IsNullOrEmpty(aSymbol) ? $"WHERE RowNum <= {anX} ORDER BY Symbol, DateTimeOpen desc;" : $"WHERE RowNum <= {anX} and symbol = '{aSymbol}' ORDER BY DateTimeOpen desc;";
            string query = @"
                WITH RankedCandles AS (
                    SELECT 
                        [RowId],
                        [DateTimeInsert],
                        [Exchange],
                        [Symbol],
                        [DateTimeOpen],
                        [DateTimeClose],
                        [Opening],
                        [Closing],
                        [Low],
                        [High],
                        [Volume],
                        [Bid],
                        [Ask],
                        [NumberOfTrades],
                        [TakerBuyBaseAssetVolume],
                        ROW_NUMBER() OVER (PARTITION BY Symbol ORDER BY DateTimeOpen desc) AS RowNum
                    FROM [Candlestick]
                )
                SELECT *
                FROM RankedCandles " +
                where;

            var candlestickTOs = new List<CandlestickTO>();
            var queryResults = Select(query, new List<Parameter>());
            foreach (var result in queryResults) {
                candlestickTOs.Add(CandlestickTO.New(result.ColumnValuePairs));
            }
            return candlestickTOs;
        }

        public List<CandlestickTO> GetAllOrderedByInsert(string aDirection, string anExchange, int anHourOffset) {
            string query = @"
                SELECT
                    [RowId],
                    [DateTimeInsert],
                    [Exchange],
                    [Symbol],
                    [DateTimeOpen],
                    [DateTimeClose],
                    [Opening],
                    [Closing],
                    [Low],
                    [High],
                    [Volume],
                    [Bid],
                    [Ask],
                    [NumberOfTrades],
                    [TakerBuyBaseAssetVolume]
                FROM [Candlestick] " + $" where exchange = '{anExchange}' AND [DateTimeInsert] >= datetime('now', 'localtime', '-{anHourOffset} hours')" +
                @" ORDER BY DateTimeInsert " + aDirection + ";";

            var candlestickTOs = new List<CandlestickTO>();
            var queryResults = Select(query, new List<Parameter>());
            foreach (var result in queryResults) {
                candlestickTOs.Add(CandlestickTO.New(result.ColumnValuePairs));
            }
            return candlestickTOs;
        }

        public List<CandlestickTO> GetByExchangeSymbol(string anExchange, string aSymbol, string aDateTimeOpen) {
            var candlestickTOs = new List<CandlestickTO>();
            var parameters = new List<Parameter>();
            parameters.Add(Parameter.New(nameof(CandlestickTO.Exchange), anExchange));
            parameters.Add(Parameter.New(nameof(CandlestickTO.Symbol), aSymbol));
            parameters.Add(Parameter.New(nameof(CandlestickTO.DateTimeOpen), ToDbDateTime(aDateTimeOpen)));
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
            parameters.Add(Parameter.New(nameof(CandlestickTO.DateTimeOpen), ToDbDateTime(aDateTimeOpen)));
            string sql = $"SELECT * from {CandlestickTO.TABLENAME} where {nameof(CandlestickTO.Exchange)} = @{nameof(CandlestickTO.Exchange)} " +
                $" AND {nameof(CandlestickTO.Symbol)} = @{nameof(CandlestickTO.Symbol)}" +
                $" AND {nameof(CandlestickTO.DateTimeOpen)} = @{nameof(CandlestickTO.DateTimeOpen)}";
            var queryResults = Select(sql, parameters);
            foreach (var result in queryResults) {
                candlestickTOs.Add(CandlestickTO.New(result.ColumnValuePairs));
            }
            return candlestickTOs.Count > 0 ? candlestickTOs[0] : null;
        }

        public CandlestickTO? GetLatestByExchangeSymbol(string anExchange, string aSymbol) {
            var candlestickTOs = new List<CandlestickTO>();
            var parameters = new List<Parameter>();
            parameters.Add(Parameter.New(nameof(CandlestickTO.Exchange), anExchange));
            parameters.Add(Parameter.New(nameof(CandlestickTO.Symbol), aSymbol));
            string sql = $"SELECT * from {CandlestickTO.TABLENAME} where {nameof(CandlestickTO.Exchange)} = @{nameof(CandlestickTO.Exchange)} " +
                $" AND {nameof(CandlestickTO.Symbol)} = @{nameof(CandlestickTO.Symbol)} order by {nameof(CandlestickTO.DateTimeOpen)} desc LIMIT 1";
            var queryResults = Select(sql, parameters);
            return queryResults.Count > 0 ? CandlestickTO.New(queryResults[0].ColumnValuePairs) : null;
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

        public List<CandlestickTO> GetAllOrderedByInsertMinutes(string aDirection, string anExchange, int aMinuteOffset) {
            string query = @"
                SELECT
                    [RowId],
                    [DateTimeInsert],
                    [Exchange],
                    [Symbol],
                    [DateTimeOpen],
                    [DateTimeClose],
                    [Opening],
                    [Closing],
                    [Low],
                    [High],
                    [Volume],
                    [Bid],
                    [Ask],
                    [NumberOfTrades],
                    [TakerBuyBaseAssetVolume]
                FROM [Candlestick] " + $" where exchange = '{anExchange}' AND [DateTimeInsert] >= datetime('now', 'localtime', '-{aMinuteOffset} minutes')" +
                @" ORDER BY DateTimeInsert " + aDirection + ";";

            var candlestickTOs = new List<CandlestickTO>();
            var queryResults = Select(query, new List<Parameter>());
            foreach (var result in queryResults) {
                candlestickTOs.Add(CandlestickTO.New(result.ColumnValuePairs));
            }
            return candlestickTOs;
        }
    }
}
