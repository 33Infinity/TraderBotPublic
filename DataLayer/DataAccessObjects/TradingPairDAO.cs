using DataTransfterObjects;

namespace DataAccessObjects {
    public class TradingPairDAO : DataAccessObject {
        public List<TradingPairTO> Get() {
            var tradingPairTOs = new List<TradingPairTO>();
            var parameters = new List<Parameter>();
            string sql = $"SELECT * from {TradingPairTO.TABLENAME}";
            var queryResults = Select(sql, parameters);
            foreach (var result in queryResults) {
                var exchange = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradingPairTO.Exchange)).Value;
                var symbol = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradingPairTO.Symbol)).Value;
                tradingPairTOs.Add(TradingPairTO.New(exchange, symbol));
            }
            return tradingPairTOs;
        }

        public List<TradingPairTO> GetByExchange(string anExchange) {
            var tradingPairTOs = new List<TradingPairTO>();
            var parameters = new List<Parameter>();
            parameters.Add(Parameter.New(nameof(TradingPairTO.Exchange), anExchange));
            string sql = $"SELECT * from {TradingPairTO.TABLENAME} where {nameof(TradingPairTO.Exchange)} = @{nameof(TradingPairTO.Exchange)}";
            var queryResults = Select(sql, parameters);
            foreach (var result in queryResults) {
                var symbol = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradingPairTO.Symbol)).Value;
                tradingPairTOs.Add(TradingPairTO.New(anExchange, symbol));
            }
            return tradingPairTOs;
        }
    }
}