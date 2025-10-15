using System.Threading.Tasks;
using System;
using Utilities;
using System.Collections.Generic;
using System.Linq;
using DataTransfterObjects;
using Trader.Utils;
using DataAccessObjects;
using Trader.Models.OpenAi;

namespace Trader.Strategies {
    public class Scalping : Strategy {
        private const int TRADING_PRICE = 500;
        const int LOOKBACK = 50;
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
                    ThreadingUtil.WaitXSeconds(60);
                }
                catch (Exception ex) {
                    Console.WriteLine(ex.Message);
                    ThreadingUtil.WaitXSeconds(5);
                    continue;
                }
            }
        }

        private void Run() {
            var dao = new TradeDAO();
            var candlestickDao = new CandlestickDAO();
            var tradeDao = new TradeDAO();
            var allData = candlestickDao.GetAllOrderedByInsert("DESC", EXCHANGE_NAME);

            var exclude = new HashSet<string>(
                (_activeTrades ?? new List<string>())
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Select(s => s.ToUpperInvariant())
            );

            var eligibleDataEnum = allData.Where(k =>
                !string.IsNullOrWhiteSpace(k.Symbol) &&
                !exclude.Contains(k.Symbol.ToUpperInvariant())
            );

            // Materialize once (used multiple times below)
            var eligibleData = eligibleDataEnum.ToList();

            // If nothing to consider, skip this minute
            if (eligibleData.Count == 0) {
                Console.WriteLine("[INFO] No eligible symbols (all are active). Skipping AI call.");
                return;
            }

            // === REQUIRE AT LEAST LOOKBACK BARS PER SYMBOL ===
            var bySym = eligibleData
                .GroupBy(k => k.Symbol!.ToUpperInvariant())
                .ToList();

            if (bySym.Count == 0) {
                Console.WriteLine("[INFO] No symbols after filtering. Skipping AI call.");
                return;
            }

            var minCount = bySym.Max(g => g.Count());
            if (minCount < LOOKBACK) {
                Console.WriteLine($"[WAIT] Only have {minCount} bars/symbol; need {LOOKBACK}. Skipping AI call this minute.");
                return;
            }

            string json = Trader.OpenAi.FeatureRequestBuilder.BuildJson(eligibleData);
            var featBySym = Newtonsoft.Json.JsonConvert
                .DeserializeObject<System.Collections.Generic.Dictionary<string, FeatureSnapshot>>(
                    json
                ) ?? new System.Collections.Generic.Dictionary<string, FeatureSnapshot>(System.StringComparer.OrdinalIgnoreCase);
            var response = AI.GetBuysAsync(json).Result;
            var decisions = Trader.OpenAi.CandleRequestBuilder.BuyDecisionParser.Parse(response);

            decisions = decisions
                .Where(d => {
                    if (d == null || string.IsNullOrWhiteSpace(d.Symbol)) return false;
                    if (!featBySym.TryGetValue(d.Symbol, out var f) || f == null) return false;

                    return f.BodyRatio <= 0.60
                        && f.VolZ50 >= 1.00
                        && d.Confidence >= 0.60;
                })
                .ToList();

            foreach (var decision in decisions) {
                if (!ValidateQuote(decision.Symbol, out double ask, out double bid)) continue;
                var rawShares = TRADING_PRICE / ask;
                var shares = Math.Floor(rawShares);
                if (shares < 1) continue;

                // Execute (sync as requested)
                var alpacaTrade = _alpacaTrader.ExecuteTradeAsync(decision.Symbol, shares.ToDecimal(), true).Result;
                if (alpacaTrade == null) continue;

                var purchasedPrice = alpacaTrade.AverageFillPrice?.ToDouble() ?? 0;
                var filledQuantity = alpacaTrade.FilledQuantity;
                if (purchasedPrice <= 0 || filledQuantity <= 0) continue;

                Console.WriteLine($"[BUY] {decision.Symbol} at {purchasedPrice:F2}");

                // Keep your existing SL/TP logic (-0.6% / +0.8%)
                var tradeTO = TradeTO.New(
                    EXCHANGE_NAME, decision.Symbol,
                    purchasedPrice * 0.994,          // stop
                    purchasedPrice * 1.008,          // target
                    purchasedPrice, 0, "OPEN", 0, decision.Symbol, 0,
                    0, 0, 0, 0, 0,
                    bid, ask, 0, 0, 0,
                    filledQuantity.ToDouble(), DateTime.Now, ask, 0, decision.Reason, decision.Confidence
                );

                dao.Insert(tradeTO);
                _entryTimestamps[decision.Symbol] = DateTime.Now;
                _activeTrades.Add(decision.Symbol);
            }

            var openTrades = tradeDao.GetByExchangeStatus(EXCHANGE_NAME, "OPEN");
            foreach(var openTrade in openTrades) {
                var entryTime = _entryTimestamps[openTrade.Symbol];
                if(!ValidateQuote(openTrade.Symbol, out double ask, out double bid)) continue;
                if (ShouldSell(openTrade, bid, allData)) {
                    if (SellConfirmed(openTrade, tradeDao)) {
                        _activeTrades.Remove(openTrade.Symbol);
                    }
                }
            }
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

        private bool ShouldSell(TradeTO trade, double currentBid, List<CandlestickTO> allData) {
            // Prefer persisted SL/TP if available, else derive
            double stop = (trade.StopLoss > 0 ? trade.StopLoss : trade.PurchasePrice * 0.994);
            double take = (trade.TakeProfit > 0 ? trade.TakeProfit : trade.PurchasePrice * 1.008);
            var last = allData.Where(c => c.Symbol != null && c.Symbol.Equals(trade.Symbol, StringComparison.OrdinalIgnoreCase)).OrderByDescending(c => c.DateTimeClose).FirstOrDefault();

            var isRed = IsRed(last);
                // 1) Hard stop
            if (currentBid <= stop) return true;

            // 2) Take profit
            if (currentBid >= take && isRed) return true;

            // 3) Time-based exit (failsafe)
            var heldMinutes = (DateTime.Now - (trade.PurchaseDate ?? DateTime.Now)).TotalMinutes;
            if (heldMinutes >= 10 && isRed) return true;

            return false;
        }

        private static bool IsRed(CandlestickTO c) => c.Closing <= c.Opening;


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

        protected override async Task InitializeExchanges(List<Exchanges.Exchange> someExchanges, string aUsername, string aSymbol) {
            someExchanges.Add(await Exchanges.CharlesSchwab.AuthenticateNew(aUsername));
        }
    }
}
