using System.Threading.Tasks;
using System;
using Utilities;
using System.Runtime.CompilerServices;
using System.Collections.Generic;
using Trader.Models;
using System.Linq;
using TDAmeritradeApi.Client.Models.Streamer;
using DataTransfterObjects;
using Trader.Utils;
using Alpaca.Markets;
using DataAccessObjects;
using Serilog;
using static SQLite.TableMapping;
using System.Security.Cryptography;
using BusinessObjects;
using Trader.Models.Bitmart.Public;
using System.Reactive;
using System.Diagnostics;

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
                        openTrade.SellPrice = current.Bid;
                        openTrade.Profit = current.Bid - openTrade.PurchasePrice;
                        openTrade.Status = "CLOSED";
                        openTrade.DateClosed = DateTime.Now;
                        var alpacaTrade = _alpacaTrader.ExecuteTradeAsync(symbol, openTrade.Shares.ToDecimal(), false).Result;
                        Console.WriteLine($"Auto-closing {symbol} (timeout) at {current.Bid}");
                        tradeDao.Update(openTrade);
                        _activeTrades.Remove(symbol);
                    }
                }
            }
        }

        private bool ShouldBuy(List<CandlestickTO> candles, string symbol, TradeDAO dao) {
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
                var shares = (TRADING_PRICE / now.Ask);
                var volumeDeltaNow = candles.Sum(each => each.Volume);
                var alpacaTrade = _alpacaTrader.ExecuteTradeAsync(symbol, shares.ToDecimal(), true).Result;
                var filledQuantity = alpacaTrade.FilledQuantity;
                if (alpacaTrade != null) {
                    Console.WriteLine($"[BUY] {symbol} VWAP Confirmed Reclaim. VWAP={vwap:F2}, NowOpen={now.Opening:F2}");
                    var tradeTO = TradeTO.New(
                            EXCHANGE_NAME,
                            symbol,
                            now.Ask * 0.996,    // Tighter stop loss (-0.4%)
                            now.Ask * 1.008,    // Tighter take profit (+0.6%)
                            now.Ask,
                            0,
                            "OPEN",
                            0,
                            now.Symbol,
                            now.Volume,
                            volumeDeltaNow,
                            0, 0, 0, 0,
                            now.Bid,
                            now.Ask,
                            0, 0, 0, filledQuantity.ToDouble(), DateTime.Now
                        );

                    Console.WriteLine($"BUY: {now.Symbol} @ {now.Ask}, Open={now.Opening}, VolDelta={volumeDeltaNow}");
                    dao.Insert(tradeTO);
                    _entryTimestamps[symbol] = DateTime.Now;
                    return true;
                }
            }

            return false;
        }



        private bool ShouldSell(TradeTO trade, double currentPrice, TradeDAO dao, List<CandlestickTO> candlesSinceEntry) {
            var takeProfit = trade.TakeProfit;
            var stopLoss = trade.StopLoss;
            var timeoutMinutes = 15; // Max hold time

            bool hitProfit = currentPrice >= takeProfit;
            bool hitStop = currentPrice <= stopLoss;
            bool timeout = (DateTime.Now - trade.PurchaseDate)?.TotalMinutes > timeoutMinutes;
            bool trailingExit = false;
            if (candlesSinceEntry.Count >= 2) {
                var last = candlesSinceEntry[0];
                trailingExit = last.Opening > last.Closing;
            }

            if (hitProfit || hitStop || timeout || trailingExit) {
                var profit = currentPrice - trade.PurchasePrice;
                trade.SellPrice = currentPrice;
                trade.Status = "CLOSED";
                trade.Profit = currentPrice - trade.PurchasePrice;
                trade.DateClosed = DateTime.Now;

                Console.WriteLine($"Selling {trade.Symbol} at {currentPrice} (Profit: {trade.Profit:F2})");
                var alpacaTrade = _alpacaTrader.ExecuteTradeAsync(trade.Symbol, trade.Shares.ToDecimal(), false).Result;
                if (alpacaTrade != null) {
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
