

using DataAccessObjects;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Trader.Exchanges;
using Utilities;

namespace Trader {
    public class HistoricalSimulator {
        private const string ADMINUSERNAME = "ADMIN";
        private const string PERIOD_TYPE = "day";
        private const int PERIOD = 1;
        private const string FREQUENCY_TYPE = "day";
        private const int FREQUENCY = 1;

        private static readonly List<string> _symbols = new List<string>
        {
            "AAPL", "ABNB", "ADBE", "AMD", "AMZN", "BABA", "BAC", "BA", "CMCSA", "COIN",
            "CRM", "CSCO", "DIS", "ETSY", "F", "FISV", "GE", "GILD", "GM", "GOOGL",
            "HOOD", "IBM", "INTC", "JPM", "KO", "MA", "MRK", "MRNA", "MSFT", "MU",
            "NFLX", "NVDA", "ORCL", "PEP", "PFE", "PINS", "PLTR", "PYPL", "QCOM", "ROKU",
            "SBUX", "SHOP", "SQ", "T", "TGT", "TXN", "UBER", "VRT", "VZ", "WFC", "WMT", "ZM"
        };

        public static void Run() {
            GetData();
        }

        private static void GetData() {
            var dao = new DataAccessObjects.CandlestickDAO();
            var startDate = new DateTime(2025, 4, 23, 0, 0, 0);
            var exchanges = new List<Exchange>();
            var candlestickDao = new CandlestickDAO();
            InitializeExchanges(exchanges, "");
            foreach (var exchange in exchanges) {
                foreach (var symbol in _symbols) {
                    var candlesticks = exchange.GetCandleSticks(symbol, startDate, 1, 1).Result;
                    foreach (var candlestick in candlesticks) {
                        var candleStickTO = DataTransfterObjects.CandlestickTO.New(exchange.Name, symbol, candlestick.DateTimeOpen, candlestick.DateTimeClose, candlestick.Open, candlestick.Close,
                            candlestick.Low, candlestick.High, candlestick.Volume, candlestick.Open, candlestick.Open, 0, 0);
                        dao.Insert(candleStickTO);
                    }
                }
            }
        }

        private static async Task InitializeExchanges(List<Exchange> someExchanges, string aSymbol) => someExchanges.Add(await Trader.Exchanges.CharlesSchwab.AuthenticateNew(ADMINUSERNAME));
    }
}
