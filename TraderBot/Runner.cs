using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Trader.Utils;

namespace Trader {
    public static class Runner {
        /// <summary>
        /// Upserts CharlesSchwab trading pairs and last prices from a NASDAQ screener CSV export
        /// (columns: Symbol, Name, Last Sale, ...).
        /// </summary>
        public static void Run(string aScreenerCsvPath) {
            var dao = new DataAccessObjects.TradingPairDAO();
            var exchange = "CharlesSchwab";
            var lines = File.ReadAllLines(aScreenerCsvPath);
            foreach (var line in lines) {
                var arr = line.Split(",");
                var symbol = arr[0];
                var lastPrice = arr[2].Replace("$", "").ToDecimal();
                var existingTradingPair = dao.GetByExchangeSymbol(exchange, symbol);
                if (existingTradingPair != null) {
                    existingTradingPair.LastTradePrice = lastPrice;
                    dao.Update(existingTradingPair);
                } else {
                    var newTradingPair = DataTransfterObjects.TradingPairTO.New(null, exchange, symbol, lastPrice);
                    dao.Insert(newTradingPair);
                }
            }
        }
    }
}
