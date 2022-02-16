using System.Collections.Generic;
using BusinessObjects;
using Microsoft.AspNetCore.Mvc;
using Web.Models;

namespace Web.Controllers {
    public class ExchangeController : ControllerBase {
        [HttpGet("~/api/Exchange/getcandlestickchart")]
        [Produces("application/json")]
        public CandlestickChart GetCandlestickChart(string anExchange, string aSymbol, int aPrecision, int anInterval, int aDuration, bool isTraditionalCandlesticks) {
            var candlestickChartBO = CandlestickChartBO.GetByExchangeSymbol(anExchange, aSymbol, aPrecision, anInterval, aDuration);
            var candlesticks = new List<Candlestick>();
            foreach(CandlestickBO candlestick in isTraditionalCandlesticks ? candlestickChartBO.Candlesticks : candlestickChartBO.HeikenAshiCandlesticks) {
                candlesticks.Add(Candlestick.New(anExchange, aSymbol, candlestick.DateTimeOpen, candlestick.DateTimeClose,
                    candlestick.Open, candlestick.Close, candlestick.Low, candlestick.High, candlestick.Volume, candlestick.Rsi, candlestick.MovingAverages));
            }
            return CandlestickChart.New(anExchange, aSymbol, candlesticks, candlestickChartBO.SupportLine, candlestickChartBO.ResistanceLine, candlestickChartBO.High, candlestickChartBO.Low);
        }

        [HttpGet("~/api/Exchange/getsymbols")]
        [Produces("application/json")]
        public List<Symbol> GetSymbols() {
            var symbols = new List<Symbol>();
            var tradingPairs = TradingPairBO.Get();
            foreach (var pair in tradingPairs) {
                symbols.Add(Symbol.New(pair.Exchange, pair.Symbol, pair.Precision));
            }
            return symbols;
        }
    }
}
