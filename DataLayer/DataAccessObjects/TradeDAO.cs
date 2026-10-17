using DataTransfterObjects;
using Utilities;

namespace DataAccessObjects {
    public class TradeDAO : DataAccessObject {

        public List<TradeTO> GetByExchangeStatus(string anExchange, string aStatus) {
            var tradeTOs = new List<TradeTO>();
            var parameters = new List<Parameter>();
            parameters.Add(Parameter.New(nameof(TradeTO.Exchange), anExchange));
            parameters.Add(Parameter.New(nameof(TradeTO.Status), aStatus));
            string sql = $"SELECT * from {TradeTO.TABLENAME} where {nameof(TradeTO.Exchange)} = @{nameof(TradeTO.Exchange)}" +
                $" AND {nameof(TradeTO.Status)} = @{nameof(TradeTO.Status)}";
            var queryResults = Select(sql, parameters);
            foreach (var result in queryResults) {
                var rowId = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.RowId)).Value.ToInteger();
                var dateTimeInsert = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.DateTimeInsert)).Value.ToDatetime();
                var symbol = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Symbol)).Value;
                var stopLoss = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.StopLoss)).Value.ToDouble();
                var takeProfit = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.TakeProfit)).Value.ToDouble();
                var purchasePrice = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.PurchasePrice)).Value.ToDouble();
                var sellPrice = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.SellPrice)).Value.ToDouble();
                var profit = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Profit)).Value.ToDouble();
                var coreSymbol = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.CoreSymbol)).Value;
                var volume = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Volume)).Value.ToDouble(); ;
                var totalVolume = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.TotalVolume)).Value.ToDouble(); ;
                var high = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.High)).Value.ToDouble(); ;
                var totalHigh = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.TotalHigh)).Value.ToDouble(); ;
                var low = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Low)).Value.ToDouble(); ;
                var totalLow = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.TotalLow)).Value.ToDouble(); ;
                var bid = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Bid)).Value.ToDouble(); ;
                var ask = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Ask)).Value.ToDouble(); ;
                var percentRange = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.PercentRange)).Value.ToDouble(); 
                var takerBuyBaseAssetVolume = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.TakerBuyBaseAssetVolume)).Value.ToDouble(); 
                var rsi = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Rsi)).Value.ToDouble(); 
                var shares = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Shares)).Value.ToDouble();
                var dateTimeClosed = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.DateClosed)).Value.ToDatetime();
                var purchaseDate = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.PurchaseDate)).Value.ToDatetime();
                var quoteBuyPrice = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.QuoteBuyPrice)).Value.ToDouble();
                var quoteSellPrice = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.QuoteSellPrice)).Value.ToDouble();
                var buyReason = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.BuyReason)).Value.ToString();
                var confidence = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Confidence)).Value.ToDouble();
                tradeTOs.Add(TradeTO.New(rowId, dateTimeInsert, anExchange, symbol, stopLoss, takeProfit, purchasePrice, sellPrice, aStatus, profit, coreSymbol,
                    volume, totalVolume, high, totalHigh, low, totalLow, bid, ask, percentRange, takerBuyBaseAssetVolume, rsi, shares, dateTimeClosed,
                    purchaseDate, quoteBuyPrice, quoteSellPrice, buyReason, confidence));
            }
            return tradeTOs;
        }

        public TradeTO? GetByExchangeStatusSymbol(string anExchange, string aStatus, string aSymbol) {
            var tradeTOs = new List<TradeTO>();
            var parameters = new List<Parameter>();
            parameters.Add(Parameter.New(nameof(TradeTO.Exchange), anExchange));
            parameters.Add(Parameter.New(nameof(TradeTO.Status), aStatus));
            parameters.Add(Parameter.New(nameof(TradeTO.Symbol), aSymbol));
            string sql = $"SELECT * from {TradeTO.TABLENAME} where {nameof(TradeTO.Exchange)} = @{nameof(TradeTO.Exchange)}" +
                $" AND {nameof(TradeTO.Status)} = @{nameof(TradeTO.Status)}" +
                $" AND {nameof(TradeTO.Symbol)} = @{nameof(TradeTO.Symbol)}";
            var queryResults = Select(sql, parameters);
            foreach (var result in queryResults) {
                var rowId = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.RowId)).Value.ToInteger();
                var dateTimeInsert = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.DateTimeInsert)).Value.ToDatetime();
                var symbol = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Symbol)).Value;
                var stopLoss = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.StopLoss)).Value.ToDouble();
                var takeProfit = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.TakeProfit)).Value.ToDouble();
                var purchasePrice = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.PurchasePrice)).Value.ToDouble();
                var sellPrice = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.SellPrice)).Value.ToDouble();
                var profit = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Profit)).Value.ToDouble();
                var coreSymbol = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.CoreSymbol)).Value;
                var volume = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Volume)).Value.ToDouble(); ;
                var totalVolume = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.TotalVolume)).Value.ToDouble(); ;
                var high = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.High)).Value.ToDouble(); ;
                var totalHigh = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.TotalHigh)).Value.ToDouble(); ;
                var low = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Low)).Value.ToDouble(); ;
                var totalLow = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.TotalLow)).Value.ToDouble(); ;
                var bid = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Bid)).Value.ToDouble(); ;
                var ask = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Ask)).Value.ToDouble(); ;
                var percentRange = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.PercentRange)).Value.ToDouble(); ;
                var takerBuyBaseAssetVolume = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.TakerBuyBaseAssetVolume)).Value.ToDouble(); ;
                var rsi = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Rsi)).Value.ToDouble(); ;
                var shares = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Shares)).Value.ToDouble();
                var dateTimeClosed = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.DateClosed)).Value.ToDatetime();
                var purchaseDate = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.PurchaseDate)).Value.ToDatetime();
                var quoteBuyPrice = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.QuoteBuyPrice)).Value.ToDouble();
                var quoteSellPrice = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.QuoteSellPrice)).Value.ToDouble();
                var buyReason = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.BuyReason)).Value.ToString();
                var confidence = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Confidence)).Value.ToDouble();
                tradeTOs.Add(TradeTO.New(rowId, dateTimeInsert, anExchange, symbol, stopLoss, takeProfit, purchasePrice, sellPrice, aStatus, profit, coreSymbol,
                    volume, totalVolume, high, totalHigh, low, totalLow, bid, ask, percentRange, takerBuyBaseAssetVolume, rsi, shares, dateTimeClosed, 
                    purchaseDate, quoteBuyPrice, quoteSellPrice, buyReason, confidence));
            }
            return tradeTOs.Count > 0 ? tradeTOs[0] : null;
        }

        public List<TradeTO> GetByExchangeSymbol(string anExchange, string aSymbol, DateTime? startDate = null) {
            var tradeTOs = new List<TradeTO>();
            var parameters = new List<Parameter>();
            parameters.Add(Parameter.New(nameof(TradeTO.Exchange), anExchange));
            parameters.Add(Parameter.New(nameof(TradeTO.Symbol), aSymbol));
            
            string dateFilter = "";
            if (startDate.HasValue) {
                parameters.Add(Parameter.New("StartDate", startDate.Value));
                dateFilter = $" AND ({nameof(TradeTO.PurchaseDate)} >= @StartDate OR {nameof(TradeTO.DateClosed)} >= @StartDate)";
            }
            
            string sql = $"SELECT * from {TradeTO.TABLENAME} where {nameof(TradeTO.Exchange)} = @{nameof(TradeTO.Exchange)}" +
                $" AND {nameof(TradeTO.Symbol)} = @{nameof(TradeTO.Symbol)}{dateFilter}" +
                $" ORDER BY {nameof(TradeTO.PurchaseDate)} ASC";
            var queryResults = Select(sql, parameters);
            foreach (var result in queryResults) {
                var rowId = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.RowId)).Value.ToInteger();
                var dateTimeInsert = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.DateTimeInsert)).Value.ToDatetime();
                var symbol = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Symbol)).Value;
                var stopLoss = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.StopLoss)).Value.ToDouble();
                var takeProfit = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.TakeProfit)).Value.ToDouble();
                var purchasePrice = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.PurchasePrice)).Value.ToDouble();
                var sellPrice = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.SellPrice)).Value.ToDouble();
                var profit = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Profit)).Value.ToDouble();
                var coreSymbol = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.CoreSymbol)).Value;
                var volume = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Volume)).Value.ToDouble();
                var totalVolume = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.TotalVolume)).Value.ToDouble();
                var high = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.High)).Value.ToDouble();
                var totalHigh = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.TotalHigh)).Value.ToDouble();
                var low = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Low)).Value.ToDouble();
                var totalLow = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.TotalLow)).Value.ToDouble();
                var bid = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Bid)).Value.ToDouble();
                var ask = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Ask)).Value.ToDouble();
                var percentRange = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.PercentRange)).Value.ToDouble();
                var takerBuyBaseAssetVolume = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.TakerBuyBaseAssetVolume)).Value.ToDouble();
                var rsi = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Rsi)).Value.ToDouble();
                var shares = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Shares)).Value.ToDouble();
                var dateTimeClosed = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.DateClosed)).Value.ToDatetime();
                var purchaseDate = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.PurchaseDate)).Value.ToDatetime();
                var quoteBuyPrice = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.QuoteBuyPrice)).Value.ToDouble();
                var quoteSellPrice = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.QuoteSellPrice)).Value.ToDouble();
                var buyReason = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.BuyReason)).Value.ToString();
                var confidence = result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Confidence)).Value.ToDouble();
                tradeTOs.Add(TradeTO.New(rowId, dateTimeInsert, anExchange, symbol, stopLoss, takeProfit, purchasePrice, sellPrice, 
                    result.ColumnValuePairs.Find(eachPair => eachPair.Key == nameof(TradeTO.Status)).Value, profit, coreSymbol,
                    volume, totalVolume, high, totalHigh, low, totalLow, bid, ask, percentRange, takerBuyBaseAssetVolume, rsi, shares, dateTimeClosed,
                    purchaseDate, quoteBuyPrice, quoteSellPrice, buyReason, confidence));
            }
            return tradeTOs;
        }
    }
}
