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
        private const string ExchangeName = "Oanda";

        private const int MinCandles = 40;
        private const int ShortMaPeriod = 8;
        private const int LongMaPeriod = 21;
        private const int MomentumLookback = 3;
        private const double StopLossFloor = 0.0004;
        private const double TakeProfitFactor = 2.0;
        private const double PositionUnits = 10000;
        private static readonly TimeSpan MaxHoldTime = TimeSpan.FromMinutes(20);

        // symbol → min ATR filter (1-min ATR(14))
        private readonly Dictionary<string, double> _minAtrBySymbol = new() {
        { "EUR_USD", 0.00030 },
        { "GBP_USD", 0.00045 },
        { "AUD_USD", 0.00035 },
        { "USD_CAD", 0.00035 },
        { "USD_JPY", 0.03   },   // note JPY quoted to 2 decimals (≈3 pips)
        { "GBP_JPY", 0.00080 }
    };

        private readonly object _sync = new();
        private PositionInfo _openPosition;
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
            Console.WriteLine("[FOREX] Strategy: SMA trend-follow with momentum & ATR filters");

            // run continuously for all supported pairs
            while (true) {
                foreach (var symbol in _minAtrBySymbol.Keys)
                    try {
                        Run(symbol);
                    }
                    catch (Exception ex) {
                        Console.WriteLine($"[ERROR] {symbol}: {ex.Message}");
                    }

                ThreadingUtil.WaitXSeconds(30);
            }
        }

        private void Run(string symbol) {
            var candlestickDao = new CandlestickDAO();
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

                if (_openPosition == null)
                    TryEnterLong(symbol, recent);
                else if (_openPosition.Symbol == symbol)
                    ManageOpenPosition(symbol, recent);
            }
        }

        private void EnsureOpenPositionState(string symbol) {
            if (_openPosition != null && _openPosition.Symbol == symbol) return;

            var trade = _tradeDao.GetByExchangeStatusSymbol(ExchangeName, "OPEN", symbol);
            if (trade == null) return;

            _openPosition = new PositionInfo {
                EntryPrice = trade.PurchasePrice,
                StopLoss = trade.StopLoss,
                TakeProfit = trade.TakeProfit,
                Units = trade.Shares,
                EnteredAt = trade.PurchaseDate ?? DateTime.UtcNow,
                Trade = trade,
                Symbol = symbol
            };

            Console.WriteLine($"[FOREX] {symbol}: resumed position at {_openPosition.EntryPrice:F5}");
        }

        private void TryEnterLong(string symbol, List<CandlestickTO> candles) {
            var closes = candles.Select(x => x.Closing).ToArray();
            var shortMa = SimpleMovingAverage(closes, ShortMaPeriod);
            var longMa = SimpleMovingAverage(closes, LongMaPeriod);
            var atr = AverageTrueRange(candles, 14);

            var minAtr = _minAtrBySymbol.TryGetValue(symbol, out var val) ? val : 0.0003;
            if (atr < minAtr) {
                Console.WriteLine($"[FOREX] {symbol}: ATR {atr:F6} < {minAtr:F6}, skipping (low volatility)");
                return;
            }

            if (!TrendIsBullish(shortMa, longMa)) return;
            if (!MomentumIsPositive(closes)) return;
            if (!RecentPullbackResolved(closes, shortMa)) return;

            var currentPrice = closes[^1];
            var stopDistance = Math.Max(atr * 1.2, StopLossFloor);
            var stopLoss = currentPrice - stopDistance;
            var takeProfit = currentPrice + stopDistance * TakeProfitFactor;

            ExecuteBuyOrder(symbol, currentPrice, stopLoss, takeProfit);
        }

        private void ExecuteBuyOrder(string symbol, double entryPrice, double stopLoss, double takeProfit) {
            try {
                var tradeResponse = _oanda.ExecuteTradeAsync(symbol, PositionUnits, true).Result;
                if (tradeResponse == null) {
                    Console.WriteLine($"[FOREX] {symbol}: order rejected");
                    return;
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
                    "SMA trend follow", 0.70
                );

                _tradeDao.Insert(trade);

                _openPosition = new PositionInfo {
                    EntryPrice = executedPrice,
                    StopLoss = stopLoss,
                    TakeProfit = takeProfit,
                    Units = executedUnits,
                    EnteredAt = now,
                    Trade = trade,
                    Symbol = symbol
                };

                Console.WriteLine($"[FOREX] LONG {symbol} @ {executedPrice:F5} | SL {stopLoss:F5} | TP {takeProfit:F5}");
            }
            catch (Exception ex) {
                Console.WriteLine($"[ERROR] {symbol} ExecuteBuyOrder: {ex.Message}");
            }
        }

        private void ManageOpenPosition(string symbol, List<CandlestickTO> candles) {
            if (_openPosition == null || _openPosition.Symbol != symbol) return;

            var currentPrice = candles.Last().Closing;
            var atr = AverageTrueRange(candles, 14);
            var trade = _openPosition.Trade;

            if (currentPrice > _openPosition.EntryPrice + atr) {
                var trailingStop = currentPrice - Math.Max(atr * 0.8, StopLossFloor);
                if (trailingStop > _openPosition.StopLoss) {
                    _openPosition.StopLoss = trailingStop;
                    if (trade != null) {
                        trade.StopLoss = trailingStop;
                        _tradeDao.Update(trade);
                    }
                    Console.WriteLine($"[FOREX] {symbol}: trailing stop -> {_openPosition.StopLoss:F5}");
                }
            }

            if (currentPrice <= _openPosition.StopLoss) { ExitPosition(symbol, currentPrice, "STOP"); return; }
            if (currentPrice >= _openPosition.TakeProfit) { ExitPosition(symbol, currentPrice, "TARGET"); return; }
            if (DateTime.UtcNow - _openPosition.EnteredAt >= MaxHoldTime)
                ExitPosition(symbol, currentPrice, "TIME");
        }

        private void ExitPosition(string symbol, double price, string reason) {
            try {
                var trade = _openPosition.Trade;
                var response = _oanda.ExecuteTradeAsync(symbol, _openPosition.Units, false).Result;
                var fill = response?.orderFillTransaction;
                var executedPrice = ParseDouble(fill?.price, price);
                var profit = (executedPrice - _openPosition.EntryPrice) * _openPosition.Units;
                var profitPips = (executedPrice - _openPosition.EntryPrice) * 10000;

                if (trade != null) {
                    trade.Status = "CLOSED";
                    trade.DateClosed = DateTime.UtcNow;
                    trade.SellPrice = executedPrice;
                    trade.QuoteSellPrice = executedPrice;
                    trade.Profit = profit;
                    trade.StopLoss = _openPosition.StopLoss;
                    trade.TakeProfit = _openPosition.TakeProfit;
                    _tradeDao.Update(trade);
                }

                Console.WriteLine($"[FOREX] EXIT {symbol} @ {executedPrice:F5} ({reason}) | Δ {profitPips:F1} pips");
                _openPosition = null;
            }
            catch (Exception ex) {
                Console.WriteLine($"[ERROR] {symbol} ExitPosition: {ex.Message}");
            }
        }

        private static bool TrendIsBullish(double shortMa, double longMa) => shortMa > longMa;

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