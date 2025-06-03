using BusinessObjects;
using DataAccessObjects;
using DataTransfterObjects;
using System;
using System.Collections.Generic;
using System.Linq;
using Utilities;

namespace Trader {
    public class BreakoutSimulator {
        private const string EXCHANGE_NAME = "SIMULATOR";
        private const int TRADING_PRICE = 100;
        private readonly Dictionary<string, TradeTO> _activeTrades = new();
        private readonly List<CandlestickTO> _allCandles;
        Dictionary<string, int> _entryCounts = new();



        public BreakoutSimulator(List<CandlestickTO> allCandles) {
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
                        if (ShouldSell(trade, now.Bid, now.DateTimeInsert ?? DateTime.Now)) {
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
            if (candles.Count < 18) return false; // Need 15 ORB + now + prev1 + prev2

            var orbCandles = candles.Skip(3).Take(15).ToList(); // [3] to [17]
            var now = candles[0];
            var prev1 = candles[1];
            var prev2 = candles[2];

            var openingHigh = orbCandles.Max(c => c.Opening);
            var avgVolume = orbCandles.Average(c => c.Volume);
            var lastOrbCandle = orbCandles.First();

            bool breakoutConfirmed = now.Opening > openingHigh && prev1.Opening > openingHigh;
            bool strongMomentum = prev1.Closing > prev1.Opening && prev2.Closing > prev2.Opening;
            bool lastOrbWasGreen = lastOrbCandle.Closing > lastOrbCandle.Opening;
            bool volumeSpike = now.Volume >= avgVolume * 2.0; // 🔹 STRONG breakout only

            if (breakoutConfirmed && strongMomentum && lastOrbWasGreen && volumeSpike) {
                Console.WriteLine($"[BUY] {symbol} ORB breakout confirmed. Open={now.Opening:F2}, Vol={now.Volume}");
                return true;
            }

            return false;
        }




        private bool ShouldSell(TradeTO trade, double currentPrice, DateTime now) {
            var takeProfit = trade.PurchasePrice * 1.014; // 🔹 +1.4% to cover spread
            var stopLoss = trade.PurchasePrice * 0.996;   // -0.4%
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
