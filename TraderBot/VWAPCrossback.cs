using BusinessObjects;
using DataAccessObjects;
using DataTransfterObjects;
using System;
using System.Collections.Generic;
using System.Linq;
using Utilities;

namespace Trader {
    public class VWAPCrossbackSimulator {
        private const string EXCHANGE_NAME = "SIMULATOR";
        private const int TRADING_PRICE = 100;
        private readonly Dictionary<string, TradeTO> _activeTrades = new();
        private readonly List<CandlestickTO> _allCandles;
        private readonly Dictionary<string, DateTime> _entryTimestamps = new();
        Dictionary<string, int> _entryCounts = new();

        public VWAPCrossbackSimulator(List<CandlestickTO> allCandles) {
            _allCandles = allCandles.OrderBy(c => c.DateTimeOpen).ToList();
        }

        public void Run() {
            var dao = new TradeDAO();
            var grouped = _allCandles.GroupBy(c => c.Symbol)
                                     .ToDictionary(g => g.Key, g => g.OrderBy(c => c.DateTimeOpen).ToList());

            var allTimestamps = _allCandles.Select(c => c.DateTimeOpen).Distinct().OrderBy(t => t).ToList();

            foreach (var timestamp in allTimestamps) {
                foreach (var symbol in grouped.Keys) {
                    var candles = grouped[symbol].Where(c => c.DateTimeOpen <= timestamp)
                                                 .OrderByDescending(c => c.DateTimeOpen)
                                                 .ToList();

                    var now = candles[0];

                    if (!_activeTrades.ContainsKey(symbol)) {
                        if (ShouldBuy(candles, symbol)) {
                            var shares = (TRADING_PRICE / now.Closing);
                            var trade = TradeTO.New(
                                EXCHANGE_NAME,
                                symbol,
                                now.Closing * 0.996,
                                now.Closing * 1.008,
                                now.Closing,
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
                            _entryTimestamps[symbol] = now.DateTimeOpen;
                            dao.Insert(trade);

                            Console.WriteLine($"[BUY] {symbol} at {now.Closing:F2} @ {now.DateTimeInsert:t}");
                        }
                    }
                    else {
                        var trade = _activeTrades[symbol];
                        var openTrade = dao.GetByExchangeStatusSymbol(EXCHANGE_NAME, "OPEN", symbol);

                        var entryTime = _entryTimestamps[symbol];
                        var candlesSinceEntry = grouped[symbol]
                            .Where(c => c.DateTimeOpen >= entryTime && c.DateTimeOpen <= timestamp)
                            .OrderByDescending(c => c.DateTimeOpen)
                            .ToList();

                        if (ShouldSell(trade, now.Closing, now.DateTimeInsert ?? DateTime.Now, candlesSinceEntry)) {
                            _activeTrades.Remove(symbol);
                            _entryTimestamps.Remove(symbol);
                            var currentBid = now.Closing;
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
            if (candles.Count < 22) return false;

            var now = candles[0];
            var prev1 = candles[1];
            var prev2 = candles[2];

            double cumulativePV = candles.Skip(1).Take(20).Sum(c => c.Opening * c.Volume);
            double cumulativeVol = candles.Skip(1).Take(20).Sum(c => c.Volume);
            if (cumulativeVol == 0) return false;

            double vwap = cumulativePV / cumulativeVol;

            bool prevBelow = prev2.Opening < vwap;
            bool prevAbove = prev1.Opening > vwap;
            bool nowStillAbove = now.Opening > vwap;
            bool confirmedCross = prevBelow && prevAbove && nowStillAbove;

            bool prev1Green = prev1.Closing > prev1.Opening;
            bool nowGreen = now.Closing > now.Opening;
            var avgVol = candles.Skip(3).Take(5).Average(c => c.Volume);
            bool volumeSpike = now.Volume >= avgVol * 2.0;

            if (confirmedCross && prev1Green && nowGreen && volumeSpike) {
                Console.WriteLine($"[BUY] {symbol} VWAP Confirmed Reclaim. VWAP={vwap:F2}, NowOpen={now.Opening:F2}");
                return true;
            }

            return false;
        }

        private bool ShouldSell(TradeTO trade, double currentPrice, DateTime now, List<CandlestickTO> candlesSinceEntry) {
            var takeProfit = trade.PurchasePrice * 1.008;
            var stopLoss = trade.PurchasePrice * 0.996;
            var timeoutMinutes = 15;

            bool hitProfit = currentPrice >= takeProfit;
            bool hitStop = currentPrice <= stopLoss;
            bool timeout = (now - trade.PurchaseDate)?.TotalMinutes > timeoutMinutes;

            bool trailingExit = false;
            if (candlesSinceEntry.Count >= 2) {
                var last = candlesSinceEntry[0];
                trailingExit = last.Opening > last.Closing;
            }

            if (hitProfit || hitStop || timeout || trailingExit) {
                var profit = currentPrice - trade.PurchasePrice;
                Console.WriteLine($"[SELL] {trade.Symbol} at {currentPrice:F2} (Profit: {profit:F2}) @ {now:t}");
                return true;
            }

            return false;
        }
    }
}
