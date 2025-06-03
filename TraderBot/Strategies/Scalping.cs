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
            var allData = candlestickDao.GetAllOrderedByInsert("DESC"); // Assumes ordered descending by time
            var grouped = allData.GroupBy(c => c.Symbol)
                                     .ToDictionary(g => g.Key, g => g.OrderBy(c => c.DateTimeOpen).ToList());

            foreach (var symbolGroup in allData.GroupBy(s => s.Symbol)) {
                var symbol = symbolGroup.Key;
                var list = symbolGroup.ToList();

                if (!_activeTrades.Contains(symbol)) {
                    if (ShouldBuy(list, symbol, tradeDao)) {
                        _activeTrades.Add(symbol);
                    }
                }
                else {
                    var timestamp = DateTime.Now;
                    var openTrade = tradeDao.GetByExchangeStatusSymbol(EXCHANGE_NAME, "OPEN", symbol);
                    var entryTime = _entryTimestamps[symbol];
                    var candlesSinceEntry = grouped[symbol]
                        .Where(c => c.DateTimeOpen >= entryTime && c.DateTimeOpen <= timestamp)
                        .OrderByDescending(c => c.DateTimeOpen)
                        .ToList();
                    var current = list[0];

                    if (ShouldSell(openTrade, current.Bid, tradeDao, candlesSinceEntry)) {
                        _activeTrades.Remove(symbol);
                    }
                    else if ((DateTime.Now - openTrade.DateTimeInsert)?.TotalMinutes > 20) {
                        // Force close stale position
                        double ask, bid;
                        var validQuote = ValidateQuote(symbol, out ask, out bid);
                        var alpacaTrade = _alpacaTrader.ExecuteTradeAsync(symbol, openTrade.Shares.ToDecimal(), false).Result;
                        var sellPrice = alpacaTrade.AverageFillPrice?.ToDouble() ?? 0;
                        openTrade.SellPrice = sellPrice;
                        openTrade.QuoteSellPrice = bid;
                        openTrade.Profit = sellPrice - openTrade.PurchasePrice;
                        openTrade.Status = "CLOSED";
                        openTrade.DateClosed = DateTime.Now;
                        Console.WriteLine($"Auto-closing {symbol} (timeout) at {sellPrice}");
                        tradeDao.Update(openTrade);
                        _activeTrades.Remove(symbol);
                    }
                }
            }
        }

        private bool ShouldBuy(List<CandlestickTO> candles, string symbol, TradeDAO dao) {
            if (DateTime.Now.TimeOfDay >= new TimeSpan(12, 0, 0)) return false;
            if (candles.Count < 22) return false;

            var now = candles[0];
            var prev1 = candles[1];
            var prev2 = candles[2];

            // Improved VWAP Calculation
            double cumulativePV = candles.Skip(1).Take(20)
                .Sum(c => ((c.High + c.Low + c.Closing) / 3) * c.Volume);
            double cumulativeVol = candles.Skip(1).Take(20)
                .Sum(c => c.Volume);
            if (cumulativeVol == 0) return false;

            double vwap = cumulativePV / cumulativeVol;

            // Enhanced Conditions
            bool prevBelowVWAP = prev2.Closing < vwap;
            bool prevCrossedAboveVWAP = prev1.Closing > vwap;
            bool nowPullbackLowTouchesVWAP = now.Low <= vwap && now.Closing > vwap;
            bool nowBodyAboveVWAP = now.Opening > vwap && now.Closing > vwap;
            bool noBodyBreakOfVWAP = now.Low < vwap && now.Opening > vwap && now.Closing > vwap;  // optional tighter filter

            bool confirmedPullback = (nowPullbackLowTouchesVWAP || nowBodyAboveVWAP || noBodyBreakOfVWAP) &&
                                      prevBelowVWAP && prevCrossedAboveVWAP;

            bool prev1Green = prev1.Closing > prev1.Opening;
            bool nowGreen = now.Closing > now.Opening;

            var avgVol = candles.Skip(3).Take(5).Average(c => c.Volume);
            bool volumeSpike = now.Volume >= avgVol * 2.0;

            if (confirmedPullback && prev1Green && nowGreen && volumeSpike) {
                double ask, bid;
                var validQuote = ValidateQuote(symbol, out ask, out bid);
                if (!validQuote) return false;

                var shares = (TRADING_PRICE / ask);
                var volumeDeltaNow = candles.Sum(each => each.Volume);

                var alpacaTrade = _alpacaTrader.ExecuteTradeAsync(symbol, shares.ToDecimal(), true).Result;
                if (alpacaTrade != null) {
                    var purchasedPrice = alpacaTrade.AverageFillPrice?.ToDouble() ?? 0;
                    var filledQuantity = alpacaTrade.FilledQuantity;

                    Console.WriteLine($"[BUY] {symbol} VWAP Confirmed Reclaim. VWAP={vwap:F2}, NowOpen={now.Opening:F2} NowClose={now.Closing:F2} CurrentPrice={ask:F2} PurchasedPrice={purchasedPrice:F2}");

                    var tradeTO = TradeTO.New(
                            EXCHANGE_NAME,
                            symbol,
                            purchasedPrice * 0.996,    // Tighter stop loss (-0.4%)
                            purchasedPrice * 1.008,    // Tighter take profit (+0.8%)
                            purchasedPrice,
                            0,
                            "OPEN",
                            0,
                            now.Symbol,
                            now.Volume,
                            volumeDeltaNow,
                            0, 0, 0, 0,
                            bid,
                            ask,
                            0, 0, 0, filledQuantity.ToDouble(), DateTime.Now, ask, 0
                        );
                    dao.Insert(tradeTO);
                    _entryTimestamps[symbol] = DateTime.Now;
                    return true;
                }
            }

            return false;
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

        private bool ShouldSell(TradeTO trade, double currentPrice, TradeDAO dao, List<CandlestickTO> candlesSinceEntry) {
            var takeProfit = trade.TakeProfit;
            var stopLoss = trade.StopLoss;
            var timeoutMinutes = 15;

            bool hitProfit = currentPrice >= takeProfit;
            bool hitStop = currentPrice <= stopLoss;
            bool timeout = (DateTime.Now - trade.PurchaseDate)?.TotalMinutes > timeoutMinutes;

            bool trailingExit = false;
            if (candlesSinceEntry.Count >= 2) {
                var last = candlesSinceEntry[0];
                trailingExit = last.Opening > last.Closing && last.Closing < trade.PurchasePrice;
            }

            bool sellTriggered = hitProfit || hitStop || timeout || trailingExit;

            if (!sellTriggered) return false;

            // Enhancement: Wait for red candle before selling
            var latestCandle = candlesSinceEntry[0];
            bool isRedCandle = latestCandle.Closing < latestCandle.Opening;
            if (!isRedCandle) {
                Console.WriteLine($"[DELAY] {trade.Symbol} sell triggered, but waiting for red candle...");
                return false;
            }

            // Proceed with sell if red candle is confirmed
            if (ValidateQuote(trade.Symbol, out double ask, out double bid)) {
                var alpacaTrade = _alpacaTrader.ExecuteTradeAsync(trade.Symbol, trade.Shares.ToDecimal(), false).Result;
                if (alpacaTrade != null) {
                    var sellPrice = alpacaTrade.AverageFillPrice?.ToDouble() ?? 0;
                    var profit = sellPrice - trade.PurchasePrice;
                    trade.SellPrice = sellPrice;
                    trade.QuoteSellPrice = bid;
                    trade.Status = "CLOSED";
                    trade.Profit = profit;
                    trade.DateClosed = DateTime.Now;

                    Console.WriteLine($"[SELL] {trade.Symbol} at {sellPrice:F2} (Profit: {profit:F2})");
                    dao.Update(trade);
                    return true;
                }
            }

            return false;
        }


        protected override async Task InitializeExchanges(List<Exchanges.Exchange> someExchanges, string aUsername, string aSymbol) {
            someExchanges.Add(await Exchanges.CharlesSchwab.AuthenticateNew(aUsername));
        }
    }
}
