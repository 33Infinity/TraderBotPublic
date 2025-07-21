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
                                 .ToDictionary(g => g.Key, g => g.OrderBy(c => c.DateTimeOpen).ToList());

            foreach (var (symbol, candles) in grouped) {
                if (candles.Count < EMA_PERIOD + LOOKBACK_HIGH) continue;

                if (!_activeTrades.Contains(symbol)) {
                    if (ShouldBuy(symbol, candles, out double stopLoss, out double takeProfit, out double entryPrice)) {
                        var units = RISK_PER_TRADE_USD / (entryPrice - stopLoss);

                        var trade = TradeTO.New(
                            EXCHANGE_NAME, symbol,
                            stopLoss, takeProfit, entryPrice,
                            0, "OPEN", 0, symbol, candles[0].Volume,
                            candles.Sum(c => c.Volume),
                            0, 0, 0, 0,
                            entryPrice, entryPrice,
                            0, 0, 0,
                            units, DateTime.Now, entryPrice, 0
                        );

                        tradeDao.Insert(trade);
                        _activeTrades.Add(symbol);
                        _entryTimestamps[symbol] = DateTime.Now;
                        Console.WriteLine($"[BUY] {symbol} at {entryPrice:F5}, SL={stopLoss:F5}, TP={takeProfit:F5}");
                    }
                }
                else {
                    var trade = tradeDao.GetByExchangeStatusSymbol(EXCHANGE_NAME, "OPEN", symbol);
                    var now = candles[0].Closing;

                    if (now >= trade.TakeProfit || now <= trade.StopLoss || (DateTime.Now - trade.PurchaseDate)?.TotalMinutes > 20) {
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

        private bool ShouldBuy(string symbol, List<CandlestickTO> candles, out double stopLoss, out double takeProfit, out double entryPrice) {
            stopLoss = takeProfit = entryPrice = 0;

            var last = candles[0];
            var highs = candles.Skip(1).Take(LOOKBACK_HIGH).Select(c => c.High).ToList();
            var recentHigh = highs.Max();

            if (last.Closing <= recentHigh) return false;

            double ema = candles.Skip(1).Take(EMA_PERIOD).Select(c => c.Closing).Average();
            if (last.Closing <= ema) return false;

            bool strongBullish = last.Closing >= last.Low + 0.8 * (last.High - last.Low);
            if (!strongBullish) return false;

            entryPrice = last.Closing;
            double pip = GetPipValue(symbol);
            stopLoss = entryPrice - STOP_LOSS_PIPS * pip;
            takeProfit = entryPrice + TAKE_PROFIT_PIPS * pip;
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
