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
                                0, 0, 0, shares, now.DateTimeOpen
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
            const int lookbackPeriod = 5;
            const double volumeSpikeMultiplier = 2.5;

            if (candles.Count < lookbackPeriod + 1)
                return false;

            var nowCandle = candles[0];
            var lookbackCandles = candles.Skip(1).Take(lookbackPeriod).ToList();

            var highestOpen = lookbackCandles.Max(c => c.Opening);
            var avgVolume = lookbackCandles.Average(c => c.Volume);

            bool breakout = nowCandle.Opening > highestOpen;
            bool volumeSpike = nowCandle.Volume > avgVolume * volumeSpikeMultiplier;

            // New: Check for gentle uptrend
            double avgEarlier = lookbackCandles.Take(lookbackPeriod / 2).Average(c => c.Opening);
            double avgLater = lookbackCandles.Skip(lookbackPeriod / 2).Average(c => c.Opening);
            bool trendUp = avgLater > avgEarlier; // Stock trending up slightly

            if (breakout && volumeSpike && trendUp) {
                Console.WriteLine($"[BUY] {symbol} breakout with volume and trend. Open={nowCandle.Opening:F2}");
                return true;
            }

            return false;
        }






        private bool ShouldSell(TradeTO trade, double currentPrice, DateTime now) {
            var takeProfit = trade.PurchasePrice * 1.007; // +0.7% Take Profit
            var stopLoss = trade.PurchasePrice * 0.996;   // -0.4% Stop Loss
            var timeoutMinutes = 10; // Tighter timeout (10 minutes)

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
