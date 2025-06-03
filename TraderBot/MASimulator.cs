using BusinessObjects;
using DataAccessObjects;
using DataTransfterObjects;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Trader {
    public class MASimulator {
        private const string EXCHANGE_NAME = "SIMULATOR";
        private const int TRADING_PRICE = 100;
        private readonly Dictionary<string, TradeTO> _activeTrades = new();
        private readonly List<CandlestickTO> _allCandles;
        private Dictionary<string, DateTime> _lastSellTimes = new();


        public MASimulator(List<CandlestickTO> allCandles) {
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
                            var shares = (TRADING_PRICE / now.Ask);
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
                                0, 0, 0, shares, now.DateTimeOpen, 0, 0
                            );
                            _activeTrades[symbol] = trade;
                            dao.Insert(trade);

                            Console.WriteLine($"[BUY] {symbol} at {now.Ask:F2} @ {now.DateTimeInsert:t}");
                        }
                    }
                    else {
                        var trade = _activeTrades[symbol];
                        var openTrade = dao.GetByExchangeStatusSymbol(EXCHANGE_NAME, "OPEN", symbol);
                        if (ShouldSell(trade, now.Bid, now.DateTimeInsert ?? DateTime.Now, candles)) {
                            _activeTrades.Remove(symbol);
                            var currentBid = now.Bid;
                            openTrade.SellPrice = currentBid;
                            openTrade.Status = "CLOSED";
                            openTrade.Profit = (currentBid - openTrade.PurchasePrice) * openTrade.Shares;
                            openTrade.DateClosed = trade.DateTimeInsert;
                            dao.Update(openTrade);
                        }
                    }
                }
            }
        }

        private bool ShouldBuy(List<CandlestickTO> candles, string symbol) {
            const int fastPeriod = 10;
            const int slowPeriod = 30;
            const double minimumMovementPercent = 0.003; // 0.3%
            const int cooldownMinutes = 3;

            if (candles.Count < slowPeriod + 6) return false;

            var now = candles[0];
            var prev1 = candles[1];
            var prev2 = candles[2];
            var prev3 = candles[3];
            var prev4 = candles[4];

            if (_lastSellTimes.TryGetValue(symbol, out var lastSellTime)) {
                if ((now.DateTimeOpen - lastSellTime).TotalMinutes < cooldownMinutes)
                    return false;
            }

            double fastMA_now = candles.Skip(0).Take(fastPeriod).Average(c => c.Opening);
            double fastMA_prev = candles.Skip(1).Take(fastPeriod).Average(c => c.Opening);
            double fastMA_prev2 = candles.Skip(2).Take(fastPeriod).Average(c => c.Opening);
            double fastMA_prev3 = candles.Skip(3).Take(fastPeriod).Average(c => c.Opening);

            double slowMA_now = candles.Skip(0).Take(slowPeriod).Average(c => c.Opening);
            double slowMA_prev = candles.Skip(1).Take(slowPeriod).Average(c => c.Opening);
            double slowMA_prev2 = candles.Skip(2).Take(slowPeriod).Average(c => c.Opening);
            double slowMA_prev3 = candles.Skip(3).Take(slowPeriod).Average(c => c.Opening);

            // Confirm crossover
            bool crossover = fastMA_prev2 < slowMA_prev2 && fastMA_prev < slowMA_prev && fastMA_now > slowMA_now;

            // New: Fast MA must have been below Slow MA for 2 previous candles
            bool fastWasBelowSlow = fastMA_prev2 < slowMA_prev2 && fastMA_prev3 < slowMA_prev3;

            // Minimum price movement check
            double minOpen = candles.Skip(1).Take(5).Min(c => c.Opening);
            double maxOpen = candles.Skip(1).Take(5).Max(c => c.Opening);
            bool strongMove = (maxOpen - minOpen) / minOpen >= minimumMovementPercent;

            // Active market check
            double last5Min = candles.Skip(1).Take(5).Min(c => c.Opening);
            double last5Max = candles.Skip(1).Take(5).Max(c => c.Opening);
            bool activeMarket = (last5Max - last5Min) / last5Min >= 0.002; // 0.2%

            // Trend rising
            double slowMA_older = candles.Skip(2).Take(slowPeriod).Average(c => c.Opening);
            bool slowMARising = slowMA_now > slowMA_older;

            // Volume check
            var avgVol = candles.Skip(1).Take(5).Average(c => c.Volume);
            bool volumeOk = now.Volume >= avgVol;

            // Final buy decision
            if (crossover && slowMARising && volumeOk && strongMove && activeMarket && fastWasBelowSlow) {
                return true;
            }

            return false;
        }







        private bool ShouldSell(TradeTO trade, double currentBid, DateTime now, List<CandlestickTO> candles) {
            var dynamicStopLoss = trade.PurchasePrice * 0.9985;   // -0.15% Stop Loss
            var timeoutMinutes = 30; // Max hold time 30 min

            bool hitStop = currentBid <= dynamicStopLoss;
            bool timeout = (now - trade.PurchaseDate)?.TotalMinutes > timeoutMinutes;

            // Must have at least two candles: now and previous
            if (candles.Count < 2)
                return hitStop || timeout;

            var nowCandle = candles[0];     // Most recent candle
            var prevCandle = candles[1];    // One candle before

            bool openLowerThanPrevious = nowCandle.Opening < prevCandle.Opening;

            if (hitStop || timeout || openLowerThanPrevious) {
                var profit = currentBid - trade.PurchasePrice;
                Console.WriteLine($"[SELL] {trade.Symbol} at {currentBid:F2} (Profit: {profit:F2}) @ {now:t}");

                _lastSellTimes[trade.Symbol] = now;

                return true;
            }

            return false;
        }









    }

}
