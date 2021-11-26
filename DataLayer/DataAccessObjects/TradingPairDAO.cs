using DataTransfterObjects;

namespace DataAccessObjects {
    public class TradingPairDAO : DataAccessObject {
        public override void Delete() {
            throw new NotImplementedException();
        }

        public List<TradingPairTO> GetByExchange(string anExchange) {
            var tradingPairTOs = new List<TradingPairTO>();
            var parameters = new List<Parameter>();
            parameters.Add(Parameter.New(nameof(TradingPairTO.ColumnNames.EXCHANGE), anExchange));
            string sql = $"SELECT * from {TradingPairTO.TABLENAME} where {TradingPairTO.ColumnNames.EXCHANGE} = @{TradingPairTO.ColumnNames.EXCHANGE}";
            var queryResults = Select(sql, parameters);
            foreach (var result in queryResults) {
                var symbol = result.ColumnValuePairs.Find(eachPair => eachPair.Key == TradingPairTO.ColumnNames.SYMBOL).Value;
                tradingPairTOs.Add(TradingPairTO.New(anExchange, symbol));
            }
            return tradingPairTOs;
        }

        public override void Update() {
            throw new NotImplementedException();
        }
    }
}
