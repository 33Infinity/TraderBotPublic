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
            if (candles.Count < 30) return false;

            var now = candles[0];

            if (now.Ask < 10) return false;

            var spread = now.Ask - now.Bid;
            var mid = (now.Ask + now.Bid) / 2;
            if (mid == 0 || (spread / mid) > 0.0035) return false; // Tighter spread

            // --- VWAP ---
            double cumulativePV = 0;
            double cumulativeVolume = 0;

            for (int i = 1; i < 30; i++) {
                var candle = candles[i];
                double price = candle.Opening; // Use Opening
                cumulativePV += price * candle.Volume;
                cumulativeVolume += candle.Volume;
            }

            if (cumulativeVolume == 0) return false;

            double vwap = cumulativePV / cumulativeVolume;

            // --- Pullback Check ---
            var pullbackPercent = (vwap - now.Opening) / vwap;
            if (pullbackPercent < 0.0035 || pullbackPercent > 0.005) return false; // Stricter pullback window

            // --- Volume Check ---
            var avgVol = candles.Skip(2).Take(5).Average(c => c.Volume);
            if (now.Volume < avgVol * 0.8) return false;

            // --- Green Candle Confirmation ---
            var prev1 = candles[1];
            if (prev1.Closing <= prev1.Opening) return false;

            // --- Momentum Bounce Confirmation ---
            if (now.Bid <= now.Opening) return false; // Bid is moving up from Open

            return true;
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
