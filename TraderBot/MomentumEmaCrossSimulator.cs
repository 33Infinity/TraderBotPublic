using BusinessObjects;
using DataAccessObjects;
using DataTransfterObjects;
using System;
using System.Collections.Generic;
using System.Linq;
using Utilities;

namespace Trader {
    public class MomentumEmaCrossSimulator {
        private const string EXCHANGE_NAME = "SIMULATOR";
        private const int TRADING_PRICE = 100;
        private readonly Dictionary<string, TradeTO> _activeTrades = new();
        private readonly List<CandlestickTO> _allCandles;
        private readonly Dictionary<string, DateTime> _entryTimestamps = new();

        private readonly Dictionary<string, List<CandlestickTO>> _candlesBySymbol = new();
        private readonly Dictionary<string, List<double>> _ema9BySymbol = new();
        private readonly Dictionary<string, List<double>> _ema21BySymbol = new();
        private readonly Dictionary<string, List<double>> _avgVol20BySymbol = new();
        private readonly Dictionary<string, bool> _pendingSellSignals = new();


        public MomentumEmaCrossSimulator(List<CandlestickTO> allCandles) {
            _allCandles = allCandles.OrderBy(c => c.DateTimeOpen).ToList();
        }

        public void Run() {
            var dao = new TradeDAO();
            var grouped = _allCandles.GroupBy(c => c.Symbol)
                                     .ToDictionary(g => g.Key, g => g.OrderBy(c => c.DateTimeOpen).ToList());

            foreach (var symbol in grouped.Keys) {
                var candles = grouped[symbol];
                _candlesBySymbol[symbol] = candles;

                BuildEmaAndAvgVol(candles, out var ema9, out var ema21, out var avgVol20);
                _ema9BySymbol[symbol] = ema9;
                _ema21BySymbol[symbol] = ema21;
                _avgVol20BySymbol[symbol] = avgVol20;
            }

            var allTimestamps = _allCandles.Select(c => c.DateTimeOpen).Distinct().OrderBy(t => t).ToList();

            foreach (var timestamp in allTimestamps) {
                foreach (var symbol in _candlesBySymbol.Keys) {
                    var candles = _candlesBySymbol[symbol];
                    var currentIndex = candles.FindIndex(c => c.DateTimeOpen == timestamp);
                    if (currentIndex < 0) continue;

                    var now = candles[currentIndex];
                    var ema9 = _ema9BySymbol[symbol];
                    var ema21 = _ema21BySymbol[symbol];
                    var avgVol20 = _avgVol20BySymbol[symbol];

                    if (!_activeTrades.ContainsKey(symbol)) {
                        var reversedCandles = candles.Take(currentIndex + 1).Reverse().ToList();
                        if (ShouldBuy(reversedCandles, ema9, ema21, avgVol20)) {
                            var shares = TRADING_PRICE / now.Closing;
                            var trade = TradeTO.New(
                                EXCHANGE_NAME, symbol,
                                now.Closing * 0.994, now.Closing * 1.008,
                                now.Closing, 0, "OPEN", 0, symbol, 0,
                                now.Volume, 0, 0, 0, 0,
                                now.Bid, now.Ask, 0, 0, 0,
                                shares, now.DateTimeOpen, 0, 0
                            );
                            _activeTrades[symbol] = trade;
                            _entryTimestamps[symbol] = now.DateTimeOpen;
                            dao.Insert(trade);

                            Console.WriteLine($"[BUY] {symbol} at {now.Closing:F2} @ {now.DateTimeInsert:t}");
                        }
                    }
                    else {
                        var trade = _activeTrades[symbol];
                        var entryTime = _entryTimestamps[symbol];
                        var openTrade = dao.GetByExchangeStatusSymbol(EXCHANGE_NAME, "OPEN", symbol);

                        var candlesSinceEntry = candles
                            .Where(c => c.DateTimeOpen >= entryTime && c.DateTimeOpen <= timestamp)
                            .OrderByDescending(c => c.DateTimeOpen)
                            .ToList();

                        if (_pendingSellSignals.ContainsKey(symbol)) {
                            // Waiting for red candle
                            if (now.Closing < now.Opening) {
                                // Red candle confirmation, sell now
                                _activeTrades.Remove(symbol);
                                _entryTimestamps.Remove(symbol);
                                _pendingSellSignals.Remove(symbol);

                                openTrade.SellPrice = now.Closing;
                                openTrade.Status = "CLOSED";
                                openTrade.Profit = (now.Closing - openTrade.PurchasePrice) * openTrade.Shares;
                                openTrade.DateClosed = now.DateTimeInsert;
                                dao.Update(openTrade);

                                Console.WriteLine($"[SELL] {symbol} at {now.Closing:F2} (Profit: {openTrade.Profit:F2}) @ {now.DateTimeInsert:t}");
                            }
                        }
                        else {
                            if (ShouldSell(trade, now.Closing, now.DateTimeInsert ?? DateTime.Now, candlesSinceEntry, ema9, ema21)) {
                                // Sell triggered, wait for red candle
                                _pendingSellSignals[symbol] = true;
                                Console.WriteLine($"[SELL TRIGGERED - waiting for red candle] {symbol} at {now.Closing:F2} @ {now.DateTimeInsert:t}");
                            }
                        }
                    }

                }
            }
        }

        private bool ShouldBuy(List<CandlestickTO> candles, List<double> ema9, List<double> ema21, List<double> avgVol20) {
            if (candles.Count < 2) return false;

            int i = 0;
            bool emaCrossUp = ema9[i] > ema21[i] && ema9[i + 1] <= ema21[i + 1];
            if (!emaCrossUp) return false;

            var now = candles[i];
            double top40 = now.Low + 0.6 * (now.High - now.Low);
            bool strongClose = now.Closing >= top40;
            bool volSpike = now.Volume >= avgVol20[i] * 1.5;

            return strongClose && volSpike;
        }

        private bool ShouldSell(TradeTO trade, double currentPrice, DateTime now, List<CandlestickTO> candlesSinceEntry, List<double> ema9, List<double> ema21) {
            double stopPrice = trade.PurchasePrice * 0.994;
            if (currentPrice <= stopPrice) return true;

            if ((now - trade.PurchaseDate)?.TotalMinutes >= 20) return true;

            int i = 0;
            bool emaCrossDown = ema9[i] < ema21[i] && ema9[i + 1] >= ema21[i + 1];
            if (emaCrossDown) return true;

            var last = candlesSinceEntry[0];
            double bottom40 = last.Low + 0.4 * (last.High - last.Low);
            return last.Closing <= bottom40;
        }

        private void BuildEmaAndAvgVol(List<CandlestickTO> candles, out List<double> ema9, out List<double> ema21, out List<double> avgVol20) {
            ema9 = new List<double>();
            ema21 = new List<double>();
            avgVol20 = new List<double>();

            double ema9Prev = candles[0].Closing;
            double ema21Prev = candles[0].Closing;
            double volSum = 0;

            for (int i = 0; i < candles.Count; i++) {
                var c = candles[i];
                ema9Prev = Ema(ema9Prev, c.Closing, 9);
                ema21Prev = Ema(ema21Prev, c.Closing, 21);
                ema9.Add(ema9Prev);
                ema21.Add(ema21Prev);

                volSum += c.Volume;
                if (i >= 20) volSum -= candles[i - 20].Volume;
                avgVol20.Add(i < 20 ? volSum / (i + 1.0) : volSum / 20.0);
            }
        }

        private double Ema(double prevEma, double price, int period) {
            double k = 2.0 / (period + 1);
            return price * k + prevEma * (1 - k);
        }
    }
}
