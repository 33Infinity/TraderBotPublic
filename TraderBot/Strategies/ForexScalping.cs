using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DataAccessObjects;
using DataTransfterObjects;
using Trader.Exchanges;
using Utilities;

namespace Trader.Strategies {
    public class ForexScalping : Strategy {
        private const string ExchangeName = "Oanda";

        private const int MinCandles = 40;
        private const int ShortMaPeriod = 8;
        private const int LongMaPeriod = 21;
        private const int MomentumLookback = 3;
        private const double StopLossFloor = 0.0004;
        private const double TakeProfitFactor = 1.0; // 1:1 RR for higher hit-rate
        private const double PositionUnits = 10000;
        private static readonly TimeSpan MaxHoldTime = TimeSpan.FromMinutes(5);

        // symbol → min ATR filter (1-min ATR(14))
        private readonly Dictionary<string, double> _minAtrBySymbol = new() {
            { "EUR_USD", 0.00025 },
            { "GBP_USD", 0.00040 },
            { "AUD_USD", 0.00030 },
            { "USD_CAD", 0.00030 },
            { "USD_JPY", 0.025   },   // note JPY quoted to 2 decimals (≈2.5 pips)
            { "GBP_JPY", 0.00070 }
        };

        private readonly object _sync = new();

        // one position per symbol instead of a single global position
        private readonly Dictionary<string, PositionInfo> _positions = new();

        private OandaExchange _oanda;
        private TradeDAO _tradeDao;

        private sealed class PositionInfo {
            public double EntryPrice { get; init; }
            public double StopLoss { get; set; }
            public double TakeProfit { get; set; }
            public double Units { get; init; }
            public DateTime EnteredAt { get; init; }
            public TradeTO Trade { get; init; }
            public string Symbol { get; init; }
        }

        public override Task Start(string aUsername, string aSymbol) {
            _oanda = new Trader.Exchanges.OandaExchange();
            _tradeDao = new TradeDAO();

            Console.WriteLine("[FOREX] Starting multi-pair scalping strategy");
            Console.WriteLine("[FOREX] Strategy: Aggressive long-only SMA breakout scalper");

            // run continuously for all supported pairs
            while (true) {
                foreach (var symbol in _minAtrBySymbol.Keys) {
                    try {
                        Run(symbol);
                    }
                    catch (Exception ex) {
                        Console.WriteLine($"[ERROR] {symbol}: {ex.Message}");
                    }
                }

                ThreadingUtil.WaitXSeconds(30);
            }
        }

        private void Run(string symbol) {
            var candlestickDao = new CandlestickDAO();

            // last 2 hours of data, ordered oldest → newest
            var data = candlestickDao
                .GetAllOrderedByInsert("DESC", ExchangeName, 2)
                .Where(c => c.Symbol == symbol)
                .OrderBy(c => c.DateTimeOpen)
                .ToList();

            if (data.Count < MinCandles) {
                Console.WriteLine($"[FOREX] {symbol}: insufficient data {data.Count}/{MinCandles}");
                return;
            }

            var recent = data.TakeLast(MinCandles).ToList();

            lock (_sync) {
                EnsureOpenPositionState(symbol);

                _positions.TryGetValue(symbol, out var position);

                if (position == null) {
                    TryEnterLong(symbol, recent);
                }
                else {
                    ManageOpenPosition(symbol, recent, position);
                }
            }
        }

        private void EnsureOpenPositionState(string symbol) {
            if (_positions.TryGetValue(symbol, out var existing) && existing != null)
                return;

            var trade = _tradeDao.GetByExchangeStatusSymbol(ExchangeName, "OPEN", symbol);
            if (trade == null) return;

            var position = new PositionInfo {
                EntryPrice = trade.PurchasePrice,
                StopLoss = trade.StopLoss,
                TakeProfit = trade.TakeProfit,
                Units = trade.Shares,
                EnteredAt = trade.PurchaseDate ?? DateTime.UtcNow,
                Trade = trade,
                Symbol = symbol
            };

            _positions[symbol] = position;

            Console.WriteLine($"[FOREX] {symbol}: resumed position at {position.EntryPrice:F5}");
        }

        private void TryEnterLong(string symbol, List<CandlestickTO> candles) {
            var closes = candles.Select(x => x.Closing).ToArray();
            var shortMa = SimpleMovingAverage(closes, ShortMaPeriod);
            var longMa = SimpleMovingAverage(closes, LongMaPeriod);
            var atr = AverageTrueRange(candles, 14);

            var minAtr = _minAtrBySymbol.TryGetValue(symbol, out var val) ? val : 0.00020;

            // Require minimum volatility and bullish trend
            if (atr < minAtr) {
                Console.WriteLine($"[FOREX] {symbol}: ATR {atr:F6} < {minAtr:F6}, skipping (low volatility)");
                return;
            }

            if (!TrendIsBullish(shortMa, longMa))
                return;

            // Aggressive but structured entry:
            //  - Last close above short MA
            //  - Last close breaks above previous candle high
            //  - At least one of the last N bars pulled back near/below the short MA
            if (candles.Count < 5)
                return;

            var last = candles[^1];
            var prev = candles[^2];

            if (!(last.Closing > shortMa && last.Closing > prev.High))
                return;

            // Pullback check in last 4 candles before the breakout bar
            var recentBeforeBreakout = candles.Skip(candles.Count - 5).Take(4);
            var pullbackFound = recentBeforeBreakout.Any(c => c.Low <= shortMa);

            if (!pullbackFound)
                return;

            var currentPrice = last.Closing;

            var stopDistance = Math.Max(atr * 1.0, StopLossFloor);
            var stopLoss = currentPrice - stopDistance;
            var takeProfit = currentPrice + stopDistance * TakeProfitFactor; // 1:1 RR

            var position = ExecuteBuyOrder(symbol, currentPrice, stopLoss, takeProfit);
            if (position != null) {
                _positions[symbol] = position;
            }
        }

        private PositionInfo ExecuteBuyOrder(string symbol, double entryPrice, double stopLoss, double takeProfit) {
            try {
                var tradeResponse = _oanda.ExecuteTradeAsync(symbol, PositionUnits, true).Result;
                if (tradeResponse == null) {
                    Console.WriteLine($"[FOREX] {symbol}: order rejected");
                    return null;
                }

                var fill = tradeResponse.orderFillTransaction;
                var executedPrice = ParseDouble(fill?.price, entryPrice);
                var executedUnits = Math.Abs(ParseDouble(fill?.units, PositionUnits));
                var now = DateTime.UtcNow;

                var trade = TradeTO.New(
                    ExchangeName, symbol,
                    stopLoss, takeProfit, executedPrice, 0, "OPEN", 0, symbol, 0,
                    0, 0, 0, 0, 0,
                    executedPrice, executedPrice, 0, 0, 0,
                    executedUnits, now, executedPrice, 0,
                    "Aggressive SMA breakout", 0.70
                );

                _tradeDao.Insert(trade);

                Console.WriteLine($"[FOREX] LONG {symbol} @ {executedPrice:F5} | SL {stopLoss:F5} | TP {takeProfit:F5}");

                return new PositionInfo {
                    EntryPrice = executedPrice,
                    StopLoss = stopLoss,
                    TakeProfit = takeProfit,
                    Units = executedUnits,
                    EnteredAt = now,
                    Trade = trade,
                    Symbol = symbol
                };
            }
            catch (Exception ex) {
                Console.WriteLine($"[ERROR] {symbol} ExecuteBuyOrder: {ex.Message}");
                return null;
            }
        }

        private void ManageOpenPosition(string symbol, List<CandlestickTO> candles, PositionInfo position) {
            if (position == null)
                return;

            var currentPrice = candles.Last().Closing;
            var atr = AverageTrueRange(candles, 14);
            var trade = position.Trade;

            // Distance between entry and SL (for R calculations)
            var stopDistance = Math.Max(Math.Abs(position.EntryPrice - position.StopLoss), StopLossFloor);

            // Move stop to breakeven once price has moved +0.5R in our favor
            if (currentPrice >= position.EntryPrice + stopDistance * 0.5 && position.StopLoss < position.EntryPrice) {
                var newStop = position.EntryPrice;
                position.StopLoss = newStop;

                if (trade != null) {
                    trade.StopLoss = newStop;
                    _tradeDao.Update(trade);
                }

                Console.WriteLine($"[FOREX] {symbol}: stop moved to breakeven @ {newStop:F5}");
            }

            // Optional: shallow trailing once > 1R in profit
            if (currentPrice >= position.EntryPrice + stopDistance) {
                var trailingStop = currentPrice - Math.Max(atr * 0.5, StopLossFloor);
                if (trailingStop > position.StopLoss) {
                    position.StopLoss = trailingStop;
                    if (trade != null) {
                        trade.StopLoss = trailingStop;
                        _tradeDao.Update(trade);
                    }
                    Console.WriteLine($"[FOREX] {symbol}: trailing stop -> {position.StopLoss:F5}");
                }
            }

            // Exit conditions
            if (currentPrice <= position.StopLoss) {
                ExitPosition(symbol, currentPrice, "STOP", position);
                return;
            }

            if (currentPrice >= position.TakeProfit) {
                ExitPosition(symbol, currentPrice, "TARGET", position);
                return;
            }

            if (DateTime.UtcNow - position.EnteredAt >= MaxHoldTime) {
                ExitPosition(symbol, currentPrice, "TIME", position);
            }
        }

        private void ExitPosition(string symbol, double price, string reason, PositionInfo position) {
            try {
                var response = _oanda.ExecuteTradeAsync(symbol, position.Units, false).Result;
                var fill = response?.orderFillTransaction;
                var executedPrice = ParseDouble(fill?.price, price);

                var profit = (executedPrice - position.EntryPrice) * position.Units;
                var profitPips = (executedPrice - position.EntryPrice) * 10000;

                var trade = _tradeDao.GetByExchangeStatusSymbol(ExchangeName, "OPEN", symbol);

                if (trade != null) {
                    trade.Status = "CLOSED";
                    trade.DateClosed = DateTime.UtcNow;
                    trade.SellPrice = executedPrice;
                    trade.QuoteSellPrice = executedPrice;
                    trade.Profit = profit;
                    trade.StopLoss = position.StopLoss;
                    trade.TakeProfit = position.TakeProfit;
                    _tradeDao.Update(trade);
                }

                Console.WriteLine($"[FOREX] EXIT {symbol} @ {executedPrice:F5} ({reason}) | Δ {profitPips:F1} pips");

                _positions[symbol] = null;
            }
            catch (Exception ex) {
                Console.WriteLine($"[ERROR] {symbol} ExitPosition: {ex.Message}");
            }
        }

        private static bool TrendIsBullish(double shortMa, double longMa) => shortMa > longMa;

        // Keeping these around if you want to experiment with stricter momentum again later
        private static bool MomentumIsPositive(double[] closes) {
            if (closes.Length < MomentumLookback + 1) return false;
            for (int i = closes.Length - MomentumLookback; i < closes.Length; i++)
                if (closes[i] <= closes[i - 1]) return false;
            return true;
        }

        private static bool RecentPullbackResolved(double[] closes, double shortMa) {
            if (closes.Length < 5) return false;
            var last = closes[^1];
            var prev = closes[^2];
            return prev < shortMa && last > shortMa;
        }

        private static double SimpleMovingAverage(double[] series, int period) =>
            series.Length < period ? series.Last() : series.TakeLast(period).Average();

        private static double AverageTrueRange(List<CandlestickTO> candles, int period) {
            if (candles.Count < period + 1) return 0;
            var trs = new List<double>();
            for (int i = 1; i < candles.Count; i++) {
                var prev = candles[i - 1];
                var curr = candles[i];
                var tr = Math.Max(curr.High - curr.Low,
                    Math.Max(Math.Abs(curr.High - prev.Closing), Math.Abs(curr.Low - prev.Closing)));
                trs.Add(tr);
            }
            return trs.TakeLast(period).Average();
        }

        private static double ParseDouble(string value, double fallback) =>
            double.TryParse(value, out var parsed) ? parsed : fallback;

        protected override async Task InitializeExchanges(List<Exchanges.Exchange> someExchanges, string aUsername, string aSymbol) {
            someExchanges.Add(await Exchanges.OandaExchange.AuthenticateNew(aUsername));
        }
    }
}
