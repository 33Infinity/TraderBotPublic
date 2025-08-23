using System.Threading.Tasks;
using System;
using Utilities;
using System.Collections.Generic;
using System.Linq;
using DataTransfterObjects;
using Trader.Utils;
using DataAccessObjects;

namespace Trader.Strategies {
    public class Scalping : Strategy {
        private const int TRADING_PRICE = 100;
        private const string EXCHANGE_NAME = "ALPACA";
        private List<string> _activeTrades;
        private readonly Dictionary<string, DateTime> _entryTimestamps = new();
        private Trader.Exchanges.AlpacaExchange _alpacaTrader;
        private readonly Dictionary<string, bool> _pendingSellSignals = new();

        public override Task Start(string aUsername, string aSymbol) {
            _activeTrades = new List<string>();
            _alpacaTrader = new Trader.Exchanges.AlpacaExchange();
            while (true) {
                try {
                    Run();
                    ThreadingUtil.WaitXSeconds(30);
                }
                catch (Exception ex) {
                    Console.WriteLine(ex.Message);
                    ThreadingUtil.WaitXSeconds(5);
                    continue;
                }
            }
        }

        private class MovingAverages {
            public double EMA3 { get; set; }
            public double EMA5 { get; set; }
            public double EMA8 { get; set; }
            public double Volume { get; set; }
        }

        private void Run() {
            var candlestickDao = new CandlestickDAO();
            var tradeDao = new TradeDAO();
            var allData = candlestickDao.GetAllOrderedByInsert("DESC", EXCHANGE_NAME);

            var grouped = allData
                .GroupBy(c => c.Symbol)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(c => c.DateTimeOpen).ToList()); // Newest → Oldest

            foreach (var symbol in grouped.Keys) {
                var candlesDescending = grouped[symbol].Take(8).ToList();

                var movingAverages = BuildEmaAndAvgVol(candlesDescending);

                if (!_activeTrades.Contains(symbol)) {
                    if (ShouldBuy(candlesDescending, movingAverages.EMA3, movingAverages.EMA5, movingAverages.EMA8, movingAverages.Volume, symbol, tradeDao)) {
                        _activeTrades.Add(symbol);
                    }
                }
                else {
                    var openTrade = tradeDao.GetByExchangeStatusSymbol(EXCHANGE_NAME, "OPEN", symbol);
                    var entryTime = _entryTimestamps[symbol];
                    var now = candlesDescending.First(); 

                    if (_pendingSellSignals.ContainsKey(symbol)) {
                        if (now.Closing < now.Opening) {
                            if (SellConfirmed(openTrade, tradeDao)) {
                                _activeTrades.Remove(symbol);
                                _pendingSellSignals.Remove(symbol);
                            }
                        }
                        else {
                            Console.WriteLine($"[WAITING] {symbol} sell signal active, waiting for red candle...");
                        }
                    }
                    else {
                        if (ShouldSell(openTrade, now.Closing)) {
                            _pendingSellSignals[symbol] = true;
                            Console.WriteLine($"[SELL TRIGGERED] {symbol} sell signal hit, waiting for red candle...");
                        }
                    }
                }
            }
        }

        private bool ShouldBuy(List<CandlestickTO> candles, double ema3, double ema5, double ema8, double avgVol8, string symbol, TradeDAO dao) {
            if (DateTime.Now.TimeOfDay >= new TimeSpan(12, 0, 0)) return false;
            if (candles.Count < 8) return false;

            if (ema3 < ema5) return false;
            if (ema5 < ema8) return false;

            var currentVolume = candles.First().Volume;
            if(currentVolume < (avgVol8 * 1.5)) return false;

            if (!ValidateQuote(symbol, out double ask, out double bid)) return false;

            var shares = TRADING_PRICE / ask;
            var alpacaTrade = _alpacaTrader.ExecuteTradeAsync(symbol, shares.ToDecimal(), true).Result;
            if (alpacaTrade == null) return false;

            var purchasedPrice = alpacaTrade.AverageFillPrice?.ToDouble() ?? 0;
            var filledQuantity = alpacaTrade.FilledQuantity;

            Console.WriteLine($"[BUY] {symbol} at {purchasedPrice:F2}");

            var tradeTO = TradeTO.New(
                EXCHANGE_NAME, symbol,
                purchasedPrice * 0.994,
                purchasedPrice * 1.008,
                purchasedPrice, 0, "OPEN", 0, symbol, currentVolume,
                candles.Sum(c => c.Volume), 0, 0, 0, 0,
                bid, ask, 0, 0, 0,
                filledQuantity.ToDouble(), DateTime.Now, ask, 0
            );

            dao.Insert(tradeTO);
            _entryTimestamps[symbol] = DateTime.Now;
            return true;
        }

        private bool ValidateQuote(string symbol, out double ask, out double bid) {
            var quote = _alpacaTrader.GetLatestQuoteAsync(symbol).Result;
            ask = quote.AskPrice.ToDouble();
            bid = quote.BidPrice.ToDouble();
            double spread = ask - bid;
            if (ask == 0 || bid == 0 || spread / ask > 0.01) {
                Console.WriteLine($"[SKIP] Spread too wide or invalid quote for {symbol} on buy");
                return false;
            }
            return true;
        }

        private bool ShouldSell(TradeTO trade, double currentPrice) {
            double stopPrice = trade.PurchasePrice * 0.994;
            if (currentPrice <= stopPrice) return true;

            if ((DateTime.Now - trade.PurchaseDate)?.TotalMinutes >= 20) return true;

            return false;
        }

        private bool SellConfirmed(TradeTO trade, TradeDAO dao) {
            if (!ValidateQuote(trade.Symbol, out double ask, out double bid)) return false;

            var alpacaTrade = _alpacaTrader.ExecuteTradeAsync(trade.Symbol, trade.Shares.ToDecimal(), false).Result;
            if (alpacaTrade != null) {
                var sellPrice = alpacaTrade.AverageFillPrice?.ToDouble() ?? 0;
                var profit = (sellPrice - trade.PurchasePrice) * trade.Shares;
                trade.SellPrice = sellPrice;
                trade.QuoteSellPrice = bid;
                trade.Status = "CLOSED";
                trade.Profit = profit;
                trade.DateClosed = DateTime.Now;

                dao.Update(trade);
                Console.WriteLine($"[SELL] {trade.Symbol} at {sellPrice:F2} (Profit: {profit:F2})");
                return true;
            }

            return false;
        }

        private MovingAverages BuildEmaAndAvgVol(List<CandlestickTO> candles) {
            var movingAverage = new MovingAverages();

            movingAverage.EMA3 = candles.Take(3).Average(c => c.Closing);
            movingAverage.EMA5 = candles.Take(5).Average(c => c.Closing);
            movingAverage.EMA8 = candles.Take(8).Average(c => c.Closing);
            movingAverage.Volume = candles.Take(8).Average(c => c.Volume);
            return movingAverage;
        }

        private double Ema(double prevEma, double price, int period) {
            double k = 2.0 / (period + 1);
            return price * k + prevEma * (1 - k);
        }

        protected override async Task InitializeExchanges(List<Exchanges.Exchange> someExchanges, string aUsername, string aSymbol) {
            someExchanges.Add(await Exchanges.CharlesSchwab.AuthenticateNew(aUsername));
        }
    }
}
