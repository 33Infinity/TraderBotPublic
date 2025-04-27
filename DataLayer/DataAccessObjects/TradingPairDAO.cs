using DataTransfterObjects;
using Utilities;

namespace DataAccessObjects {
    public class TradingPairDAO : DataAccessObject {
        public List<TradingPairTO> Get() {
            var tradingPairTOs = new List<TradingPairTO>();
            var parameters = new List<Parameter>();
            string sql = $"SELECT * from {TradingPairTO.TABLENAME}";
            var queryResults = Select(sql, parameters);
            foreach (var result in queryResults) {
                var rowId = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradingPairTO.RowId)).Value.ToInteger();
                var exchange = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradingPairTO.Exchange)).Value;
                var symbol = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradingPairTO.Symbol)).Value;
                var lastPrice = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradingPairTO.LastTradePrice)).Value;
                if(string.IsNullOrEmpty(lastPrice)) {
                    lastPrice = "0";
                }
                tradingPairTOs.Add(TradingPairTO.New(rowId, exchange, symbol, Convert.ToDecimal(lastPrice)));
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
                var rowId = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradingPairTO.RowId)).Value.ToInteger();
                var symbol = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradingPairTO.Symbol)).Value;
                var lastPrice = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradingPairTO.LastTradePrice)).Value;
                if (string.IsNullOrEmpty(lastPrice)) {
                    lastPrice = "0";
                }
                tradingPairTOs.Add(TradingPairTO.New(rowId, anExchange, symbol, Convert.ToDecimal(lastPrice)));
            }
            return tradingPairTOs;
        }

        public TradingPairTO GetByExchangeSymbol(string anExchange, string aSymbol) {
            var tos = GetByExchange(anExchange);
            return tos.FirstOrDefault(each => each.Symbol.ToUpper() == aSymbol.ToUpper());
        }

        public override void Delete(DataTransferObject aTransferObject) => base.Delete(aTransferObject);
    }
}