using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DataAccessObjects;
using DataTransfterObjects;
using Trader.Exchanges;
using Trader.Utils;
using Utilities;

namespace Trader.Strategies {
    public class ForexScalping : Strategy {
        private const double RISK_PER_TRADE_USD = 100; // Position sizing based on $100 risk
        private const int EMA_PERIOD = 21;
        private const int LOOKBACK_HIGH = 3; // Breakout above past 3 candles
        private const double TAKE_PROFIT_PIPS = 10;
        private const double STOP_LOSS_PIPS = 5;
        private const string EXCHANGE_NAME = "Oanda";

        private List<string> _activeTrades;
        private readonly Dictionary<string, DateTime> _entryTimestamps = new();
        private OandaExchange _oanda;

        public override Task Start(string aUsername, string aSymbol) {
            _activeTrades = new List<string>();
            _oanda = new Trader.Exchanges.OandaExchange();
            while (true) {
                try {
                    Run();
                    ThreadingUtil.WaitXSeconds(30);
                }
                catch (Exception ex) {
                    Console.WriteLine("[ERROR] " + ex);
                    ThreadingUtil.WaitXSeconds(5);
                }
            }
        }

        private void Run() {
            var dao = new CandlestickDAO();
            var tradeDao = new TradeDAO();
            var allData = dao.GetAllOrderedByInsert("DESC", EXCHANGE_NAME);

            var grouped = allData.GroupBy(c => c.Symbol)
                                 .ToDictionary(g => g.Key, g => g.OrderByDescending(c => c.DateTimeOpen).ToList());

            foreach (var (symbol, candles) in grouped) {
                if (candles.Count < 30) continue;

                if (!_activeTrades.Contains(symbol)) {
                    var topCandles = candles.Take(30).ToList();
                    if (ShouldBuy(symbol, topCandles, out double stopLoss, out double takeProfit, out double entryPrice)) {
                        var units = RISK_PER_TRADE_USD / (entryPrice - stopLoss);

                        var trade = TradeTO.New(
                            EXCHANGE_NAME, symbol,
                            stopLoss, takeProfit, entryPrice,
                            0, "OPEN", 0, symbol, candles[0].Volume,
                            candles.Sum(c => c.Volume),
                            0, 0, 0, 0,
                            entryPrice, entryPrice,
                            0, 0, 0,
                            units, DateTime.Now, entryPrice, 0, "", 0
                        );

                        tradeDao.Insert(trade);
                        _activeTrades.Add(symbol);
                        _entryTimestamps[symbol] = DateTime.Now;
                    }
                }
                else {
                    var trade = tradeDao.GetByExchangeStatusSymbol(EXCHANGE_NAME, "OPEN", symbol);
                    var now = candles[0].Closing;


                    if (now >= trade.TakeProfit || now <= trade.StopLoss || (DateTime.Now - trade.PurchaseDate)?.TotalMinutes > 20) {
                        var tradeResponse = _oanda.ExecuteTradeAsync(symbol, 1000, false).Result;

                        if (tradeResponse == null) {
                            Console.WriteLine($"[FAILED] Trade not executed for {symbol}");
                        }
                        else {

                            trade.Status = "CLOSED";
                            trade.DateClosed = DateTime.Now;
                            trade.SellPrice = now;
                            trade.Profit = (now - trade.PurchasePrice) * trade.Shares;
                            tradeDao.Update(trade);

                            _activeTrades.Remove(symbol);
                            Console.WriteLine($"[SELL] {symbol} at {now:F5} (Profit: {trade.Profit:F2})");
                        }
                    }
                }
            }
        }

        private bool ShouldBuy(string symbol, List<CandlestickTO> candles, out double stopLoss, out double takeProfit, out double entryPrice) {
            stopLoss = takeProfit = entryPrice = 0;


            var last = candles[0];
            // Set entry and risk/reward
            entryPrice = last.Closing;
            double pip = GetPipValue(symbol);
            stopLoss = entryPrice - STOP_LOSS_PIPS * pip;
            takeProfit = entryPrice + TAKE_PROFIT_PIPS * pip;

            var tradeResponse = _oanda.ExecuteTradeAsync(symbol, 1000, true).Result;

            if (tradeResponse == null) {
                Console.WriteLine($"[FAILED] Buy trade not executed for {symbol}");
                return false;
            }

            Console.WriteLine($"[BUY] {symbol} @ {entryPrice:F5}");
            return true;
        }


        private double GetPipValue(string symbol) {
            return symbol.EndsWith("JPY") ? 0.01 : 0.0001;
        }

        protected override async Task InitializeExchanges(List<Exchanges.Exchange> someExchanges, string aUsername, string aSymbol) {
            someExchanges.Add(await Exchanges.CharlesSchwab.AuthenticateNew(aUsername));
        }
    }
}
