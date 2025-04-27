using BusinessObjects;
using DataAccessObjects;
using DataTransfterObjects;
using System;
using System.Collections.Generic;
using System.Linq;
using Utilities;

namespace Trader {
    public class ScalpingSimulator {
        private const string EXCHANGE_NAME = "SIMULATOR";
        private const int TRADING_PRICE = 100;
        private readonly Dictionary<string, TradeTO> _activeTrades = new();
        private readonly List<CandlestickTO> _allCandles;

        public ScalpingSimulator(List<CandlestickTO> allCandles) {
            // Assume candles sorted ascending by DateTime (oldest first)
            _allCandles = allCandles.OrderBy(c => c.DateTimeOpen).ToList();
        }

        public void Run() {
            var dao = new TradeDAO();
            var grouped = _allCandles.GroupBy(c => c.Symbol)
                                     .ToDictionary(g => g.Key, g => g.OrderBy(c => c.DateTimeOpen).ToList());

            // Find the master time range
            var allTimestamps = _allCandles.Select(c => c.DateTimeOpen).Distinct().OrderBy(t => t).ToList();

            foreach (var timestamp in allTimestamps) {
                foreach (var symbol in grouped.Keys) {
                    var candles = grouped[symbol].Where(c => c.DateTimeOpen <= timestamp)
                                                 .OrderByDescending(c => c.DateTimeOpen)
                                                 .ToList();

                    var now = candles[0];

                    if (!_activeTrades.ContainsKey(symbol)) {
                        if (ShouldBuy(candles, symbol)) {
                            var shares = (TRADING_PRICE / now.Ask).ToInteger();
                            var trade = TradeTO.New(
                                EXCHANGE_NAME,
                                symbol,
                                now.Ask * 0.996,
                                now.Ask * 1.006,
                                now.Ask,
                                0,
                                "OPEN",
                                0,
                                symbol,
                                0, now.Volume,
                                0, 0, 0, 0,
                                now.Bid, now.Ask,
                                0, 0, 0, shares
                            );

                            trade.DateTimeInsert = now.DateTimeInsert;
                            _activeTrades[symbol] = trade;
                            dao.Insert(trade);

                            Console.WriteLine($"[BUY] {symbol} at {now.Ask:F2} @ {now.DateTimeInsert:t}");
                        }
                    }
                    else {
                        var trade = _activeTrades[symbol];
                        var openTrade = dao.GetByExchangeStatusSymbol(EXCHANGE_NAME, "OPEN", symbol);
                        if (ShouldSell(trade, now.Bid, now.DateTimeInsert ?? DateTime.Now)) {
                            _activeTrades.Remove(symbol);
                            var currentBid = now.Bid;
                            openTrade.SellPrice = currentBid;
                            openTrade.Status = "CLOSED";
                            openTrade.Profit = (currentBid - openTrade.PurchasePrice) * openTrade.Shares;
                            openTrade.DateClosed = DateTime.Now;
                            dao.Update(openTrade);
                        }
                    }
                }
            }
        }

        private bool ShouldBuy(List<CandlestickTO> candles, string symbol) {
            const int fastPeriod = 8;
            const int slowPeriod = 20;

            if (candles.Count < slowPeriod + 2) return false; // Need at least slow MA + 2 candles

            var now = candles[0];
            var prev1 = candles[1];

            // --- Calculate Fast MA ---
            double fastMA_now = candles.Skip(0).Take(fastPeriod).Average(c => c.Opening);
            double fastMA_prev = candles.Skip(1).Take(fastPeriod).Average(c => c.Opening);

            // --- Calculate Slow MA ---
            double slowMA_now = candles.Skip(0).Take(slowPeriod).Average(c => c.Opening);
            double slowMA_prev = candles.Skip(1).Take(slowPeriod).Average(c => c.Opening);

            // --- Entry Condition: Crossover ---
            bool prevFastBelowSlow = fastMA_prev < slowMA_prev;
            bool nowFastAboveSlow = fastMA_now > slowMA_now;

            if (prevFastBelowSlow && nowFastAboveSlow) {
                return true;
            }

            return false;
        }




        private bool ShouldSell(TradeTO trade, double currentBid, DateTime now) {
            var dynamicTakeProfit = trade.PurchasePrice * 1.0035; // +0.35%
            var dynamicStopLoss = trade.PurchasePrice * 0.997;    // -0.3%

            bool hitProfit = currentBid >= dynamicTakeProfit;
            bool hitStop = currentBid <= dynamicStopLoss;
            bool timeout = (now - trade.DateTimeInsert)?.TotalMinutes > 5;

            if (hitProfit || hitStop || timeout) {
                var profit = currentBid - trade.PurchasePrice;
                Console.WriteLine($"[SELL] {trade.Symbol} at {currentBid:F2} (Profit: {profit:F2}) @ {now:t}");
                return true;
            }

            return false;
        }



    }

}
