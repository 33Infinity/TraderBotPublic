using DataTransfterObjects;
using Utilities;

namespace DataAccessObjects {
    public class TradeDAO : DataAccessObject {

        public override void Delete() {
            throw new NotImplementedException();
        }

        public List<TradeTO> GetByExchangeStatus(string anExchange, string aStatus) {
            var tradeTOs = new List<TradeTO>();
            var parameters = new List<Parameter>();
            parameters.Add(Parameter.New(nameof(TradeTO.Exchange), anExchange));
            parameters.Add(Parameter.New(nameof(TradeTO.Status), aStatus));
            string sql = $"SELECT * from {TradeTO.TABLENAME} where {nameof(TradeTO.Exchange)} = @{nameof(TradeTO.Exchange)}" +
                $" AND {nameof(TradeTO.Status)} = @{nameof(TradeTO.Status)}";
            var queryResults = Select(sql, parameters);
            foreach (var result in queryResults) {
                var symbol = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Symbol)).Value;
                var stopLoss = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.StopLoss)).Value.ToDouble();
                var takeProfit = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.TakeProfit)).Value.ToDouble();
                var purchasePrice = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.PurchasePrice)).Value.ToDouble();
                var sellPrice = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.SellPrice)).Value.ToDouble();
                var coreSymbol = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.CoreSymbol)).Value;
                tradeTOs.Add(TradeTO.New(anExchange, symbol, stopLoss, takeProfit, purchasePrice, sellPrice, aStatus, coreSymbol));
            }
            return tradeTOs;
        }
    }
}
