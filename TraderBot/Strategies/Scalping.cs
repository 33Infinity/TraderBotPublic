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

namespace Trader.Strategies {
    public class Scalping : Strategy {
        private const int TRADING_PRICE = 100;
        private const string EXCHANGE_NAME = "SCHWAB";
        private List<string> _activeTrades;
        public override Task Start(string aUsername, string aSymbol) {
            _activeTrades = new List<string>();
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
            var allData = candlestickDao.GetTopX(6); // Assumes ordered descending by time

            foreach (var symbolGroup in allData.GroupBy(s => s.Symbol)) {
                var symbol = symbolGroup.Key;
                var list = symbolGroup.ToList();

                if (!_activeTrades.Contains(symbol)) {
                    if (ShouldBuy(list, symbol, tradeDao)) {
                        _activeTrades.Add(symbol);
                    }
                }
                else {
                    var openTrade = tradeDao.GetByExchangeStatusSymbol(EXCHANGE_NAME, "OPEN", symbol);
                    var current = list[0];

                    if (ShouldSell(openTrade, current.Bid, tradeDao)) {
                        _activeTrades.Remove(symbol);
                    }
                    else if ((DateTime.Now - openTrade.DateTimeInsert)?.TotalMinutes > 10) {
                        // Force close stale position
                        openTrade.SellPrice = current.Bid;
                        openTrade.Profit = current.Bid - openTrade.PurchasePrice;
                        openTrade.Status = "CLOSED";
                        openTrade.DateClosed = DateTime.Now;

                        Console.WriteLine($"Auto-closing {symbol} (timeout) at {current.Bid}");
                        tradeDao.Update(openTrade);
                        _activeTrades.Remove(symbol);
                    }
                }
            }
        }

        private bool ShouldBuy(List<CandlestickTO> candles, string symbol, TradeDAO dao) {
            var now = candles[0];
            const int lookbackPeriod = 5;
            const double requiredDropPercent = 0.01; // -1.0% drop in Openings
            const double smallBodyPercent = 0.0015; // 0.15% body size to detect slowing

            if (candles.Count < lookbackPeriod + 1)
                return false;

            // Lookback range (previous candles only, skip now)
            var lookbackCandles = candles.Skip(1).Take(lookbackPeriod).ToList();

            var highestOpen = lookbackCandles.Max(c => c.Opening);
            var lowestOpen = lookbackCandles.Min(c => c.Opening);

            double dropPercent = (highestOpen - lowestOpen) / highestOpen;

            if (dropPercent < requiredDropPercent)
                return false;

            // Confirm slowing by checking previous candle (NOT now)
            var prevCandle = candles[1];

            double bodySize = Math.Abs(prevCandle.Closing - prevCandle.Opening) / prevCandle.Opening;
            bool smallBody = bodySize < smallBodyPercent;
            bool greenCandle = prevCandle.Closing > prevCandle.Opening;
            var shares = (TRADING_PRICE / now.Ask);
            var volumeDeltaNow = candles.Sum(each => each.Volume);

            if (smallBody && greenCandle) {
                var tradeTO = TradeTO.New(
                        EXCHANGE_NAME,
                        symbol,
                        now.Ask * 0.996,    // Tighter stop loss (-0.4%)
                        now.Ask * 1.006,    // Tighter take profit (+0.6%)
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
                        0, 0, 0, shares, DateTime.Now
                    );

                tradeTO.DateTimeInsert = DateTime.Now;

                Console.WriteLine($"BUY: {now.Symbol} @ {now.Ask}, Open={now.Opening}, VolDelta={volumeDeltaNow}");
                dao.Insert(tradeTO);
                return true;
            }

            return false;
        }



        private bool ShouldSell(TradeTO trade, double currentPrice, TradeDAO dao) {
            var takeProfit = trade.PurchasePrice * 1.006; // +0.6% TP
            var stopLoss = trade.PurchasePrice * 0.997;   // -0.3% SL
            var timeoutMinutes = 20; // Max hold time

            bool hitProfit = currentPrice >= takeProfit;
            bool hitStop = currentPrice <= stopLoss;
            bool timeout = (DateTime.Now - trade.PurchaseDate)?.TotalMinutes > timeoutMinutes;

            if (hitProfit || hitStop || timeout) {
                var profit = currentPrice - trade.PurchasePrice;
                Console.WriteLine($"[SELL] {trade.Symbol} at {currentPrice:F2} (Profit: {profit:F2}) @ {DateTime.Now:t}");
                trade.SellPrice = currentPrice;
                trade.Status = "CLOSED";
                trade.Profit = currentPrice - trade.PurchasePrice;
                trade.DateClosed = DateTime.Now;

                Console.WriteLine($"Selling {trade.Symbol} at {currentPrice} (Profit: {trade.Profit:F2})");
                dao.Update(trade);
                return true;
            }

            return false;
        }

        protected override async Task InitializeExchanges(List<Exchanges.Exchange> someExchanges, string aUsername, string aSymbol) {
            someExchanges.Add(await Exchanges.CharlesSchwab.AuthenticateNew(aUsername));
        }
    }
}
