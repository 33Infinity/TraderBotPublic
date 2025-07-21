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

        private readonly Dictionary<string, List<double>> _ema9BySymbol = new();
        private readonly Dictionary<string, List<double>> _ema21BySymbol = new();
        private readonly Dictionary<string, List<double>> _avgVol20BySymbol = new();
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
                    //dont give a fuck keep pushing
                }
            }
        }

        private void Run() {
            var candlestickDao = new CandlestickDAO();
            var tradeDao = new TradeDAO();
            var allData = candlestickDao.GetAllOrderedByInsert("DESC", EXCHANGE_NAME);

            var grouped = allData.GroupBy(c => c.Symbol)
                                 .ToDictionary(g => g.Key, g => g.OrderBy(c => c.DateTimeOpen).ToList());

            foreach (var symbol in grouped.Keys) {
                var candles = grouped[symbol];
                List<double> ema9, ema21, avgVol20;

                if (!_ema9BySymbol.ContainsKey(symbol)) {
                    BuildEmaAndAvgVol(candles, out ema9, out ema21, out avgVol20);
                    _ema9BySymbol[symbol] = ema9;
                    _ema21BySymbol[symbol] = ema21;
                    _avgVol20BySymbol[symbol] = avgVol20;
                }
                else {
                    ema9 = _ema9BySymbol[symbol];
                    ema21 = _ema21BySymbol[symbol];
                    avgVol20 = _avgVol20BySymbol[symbol];
                }

                var now = candles[0];

                if (!_activeTrades.Contains(symbol)) {
                    var reversed = candles.Take(ema9.Count).Reverse().ToList();
                    if (ShouldBuy(reversed, ema9, ema21, avgVol20, symbol, tradeDao)) {
                        _activeTrades.Add(symbol);
                    }
                }
                else {
                    var openTrade = tradeDao.GetByExchangeStatusSymbol(EXCHANGE_NAME, "OPEN", symbol);
                    var entryTime = _entryTimestamps[symbol];
                    var candlesSinceEntry = candles
                        .Where(c => c.DateTimeOpen >= entryTime && c.DateTimeOpen <= now.DateTimeOpen)
                        .OrderByDescending(c => c.DateTimeOpen)
                        .ToList();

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
                        if (ShouldSell(openTrade, now.Closing, candlesSinceEntry, ema9, ema21)) {
                            _pendingSellSignals[symbol] = true;
                            Console.WriteLine($"[SELL TRIGGERED] {symbol} sell signal hit, waiting for red candle...");
                        }
                    }
                }
            }
        }


        private bool ShouldBuy(List<CandlestickTO> candles, List<double> ema9, List<double> ema21, List<double> avgVol20, string symbol, TradeDAO dao) {
            if (DateTime.Now.TimeOfDay >= new TimeSpan(12, 0, 0)) return false;
            if (candles.Count < 2) return false;

            int i = 0;
            bool emaCrossUp = ema9[i] > ema21[i] && ema9[i + 1] <= ema21[i + 1];
            if (!emaCrossUp) return false;

            var now = candles[i];
            double top40 = now.Low + 0.6 * (now.High - now.Low);
            bool strongClose = now.Closing >= top40;
            bool volSpike = now.Volume >= avgVol20[i] * 1.5;
            if (!strongClose || !volSpike) return false;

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
                purchasedPrice, 0, "OPEN", 0, symbol, now.Volume,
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
            if (ask == 0 || bid == 0 || spread / ask > 0.01) // skip wide spreads
            {
                Console.WriteLine($"[SKIP] Spread too wide or invalid quote for {symbol} on buy");
                return false;
            }
            return true;
        }

        private bool ShouldSell(TradeTO trade, double currentPrice, List<CandlestickTO> candlesSinceEntry, List<double> ema9, List<double> ema21) {
            double stopPrice = trade.PurchasePrice * 0.994;
            if (currentPrice <= stopPrice) return true;

            if ((DateTime.Now - trade.PurchaseDate)?.TotalMinutes >= 20) return true;

            int i = 0;
            bool emaCrossDown = ema9[i] < ema21[i] && ema9[i + 1] >= ema21[i + 1];
            if (emaCrossDown) return true;

            var last = candlesSinceEntry[0];
            double bottom40 = last.Low + 0.4 * (last.High - last.Low);
            return last.Closing <= bottom40;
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

        private void BuildEmaAndAvgVol(List<CandlestickTO> candles, out List<double> ema9, out List<double> ema21, out List<double> avgVol20) {
            ema9 = new();
            ema21 = new();
            avgVol20 = new();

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


        protected override async Task InitializeExchanges(List<Exchanges.Exchange> someExchanges, string aUsername, string aSymbol) {
            someExchanges.Add(await Exchanges.CharlesSchwab.AuthenticateNew(aUsername));
        }
    }
}
