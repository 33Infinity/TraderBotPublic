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
            var allData = candlestickDao.GetTopX(5); // Assumes ordered descending by time

            foreach (var symbolGroup in allData.GroupBy(s => s.Symbol)) {
                var symbol = symbolGroup.Key;
                var list = symbolGroup.ToList();

                if (!_activeTrades.Contains(symbol)) {
                    if (ShouldBuy(list, tradeDao)) {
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

        public bool ShouldBuy(List<CandlestickTO> data, TradeDAO dao) {
            if (data.Count < 6) return false;

            var now = data[0];       // Most recent candle (closing always 0 — ignore it)
            var prev1 = data[1];
            var prev2 = data[2];
            var prev3 = data[3];
            var prev4 = data[4];
            var prev5 = data[5];

            // Price filter
            if (now.Ask < 10) return false;

            // Spread filter
            var spread = now.Ask - now.Bid;
            var mid = (now.Ask + now.Bid) / 2;
            if (mid == 0 || (spread / mid) >= 0.003) return false;

            // Momentum filter: Open price rising (or staying strong)
            if (!(now.Opening > prev1.Opening &&
                  prev1.Opening > prev2.Opening)) return false;

            // Optional: Breakout condition - current Open above recent closes
            if (now.Opening <= prev1.Closing || now.Opening <= prev2.Closing) return false;

            // Volume spike: use previous candles only
            var volumeDeltaNow = prev1.Volume - prev2.Volume;
            var avgVolDelta = ((prev2.Volume - prev3.Volume) + (prev3.Volume - prev4.Volume) + (prev4.Volume - prev5.Volume)) / 3;
            if (volumeDeltaNow < avgVolDelta * 1.5) return false;

            var tradeTO = TradeTO.New(
                EXCHANGE_NAME,
                now.Symbol,
                now.Ask * 0.995,    // Stop loss
                now.Ask * 1.01,     // Take profit
                now.Ask,            // Entry at ask
                0,
                "OPEN",
                0,
                now.Symbol,
                volumeDeltaNow,
                now.Volume,
                0, 0, 0, 0,
                now.Bid,
                now.Ask,
                0, 0, 0, 0
            );

            tradeTO.DateTimeInsert = DateTime.Now;

            Console.WriteLine($"BUY: {now.Symbol} @ {now.Ask}, Open={now.Opening}, VolDelta={volumeDeltaNow}");
            dao.Insert(tradeTO);

            return true;
        }




        public static bool ShouldSell(TradeTO trade, double currentBid, TradeDAO dao) {
            var profitTarget = trade.TakeProfit;
            var stopLoss = trade.StopLoss;

            bool shouldSell = currentBid >= profitTarget || currentBid <= stopLoss;

            if (shouldSell) {
                trade.SellPrice = currentBid;
                trade.Status = "CLOSED";
                trade.Profit = currentBid - trade.PurchasePrice;
                trade.DateClosed = DateTime.Now;

                Console.WriteLine($"Selling {trade.Symbol} at {currentBid} (Profit: {trade.Profit:F2})");
                dao.Update(trade);
            }

            return shouldSell;
        }




        protected override async Task InitializeExchanges(List<Exchanges.Exchange> someExchanges, string aUsername, string aSymbol) {
            someExchanges.Add(await Exchanges.CharlesSchwab.AuthenticateNew(aUsername));
        }
    }
}
