using BusinessObjects;
using DataAccessObjects;
using DataTransfterObjects;
using System;
using System.Collections.Generic;
using System.Linq;
using Utilities;

namespace Trader {
    public class MicroPullbackSimulator {
        private const string EXCHANGE_NAME = "SIMULATOR";
        private const int TRADING_PRICE = 1000;
        private readonly Dictionary<string, TradeTO> _activeTrades = new();
        private readonly List<CandlestickTO> _allCandles;
        Dictionary<string, int> _entryCounts = new();



        public MicroPullbackSimulator(List<CandlestickTO> allCandles) {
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
                    //Console.Write($"Total candles for {symbol} is {candles.Count}");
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
                        if (ShouldSell(trade, now.Opening, now.DateTimeInsert ?? DateTime.Now)) {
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
            const int fastMA = 10;
            const int slowMA = 20;

            if (candles.Count < slowMA + 2)
                return false;

            var now = candles[0];
            var prev1 = candles[1];
            var prev2 = candles[2];

            var fastMA_now = candles.Skip(0).Take(fastMA).Average(c => c.Opening);
            var slowMA_now = candles.Skip(0).Take(slowMA).Average(c => c.Opening);

            bool strongTrend = (fastMA_now - slowMA_now) / slowMA_now > 0.002; // e.g. MA gap > 0.2%
            bool twoCandlePullback = now.Opening < prev1.Opening && prev1.Opening < prev2.Opening;

            // Require previous candle was green to confirm momentum still exists
            bool prevWasGreen = prev1.Closing > prev1.Opening;

            if (strongTrend && twoCandlePullback && prevWasGreen) {
                Console.WriteLine($"[BUY] {symbol} refined pullback. O={now.Opening:F2}");
                return true;
            }

            return false;
        }





        private bool ShouldSell(TradeTO trade, double currentPrice, DateTime now) {
            var takeProfit = trade.PurchasePrice * 1.01;   // +1.0%
            var stopLoss = trade.PurchasePrice * 0.996;    // -0.4%
            var timeoutMinutes = 15;

            bool hitProfit = currentPrice >= takeProfit;
            bool hitStop = currentPrice <= stopLoss;
            bool timeout = (now - trade.PurchaseDate)?.TotalMinutes > timeoutMinutes;

            if (hitProfit || hitStop || timeout) {
                var profit = currentPrice - trade.PurchasePrice;
                Console.WriteLine($"[SELL] {trade.Symbol} at {currentPrice:F2} (Profit: {profit:F2}) @ {now:t}");
                return true;
            }

            return false;
        }












    }

}
