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
    public enum MarketRegime {
        Unknown,
        Trending,
        Ranging,
        HighVolatility,
        LowVolatility
    }
    public class Scalping : Strategy {
        private const int BASE_TRADING_PRICE = 500;
        private const int MAX_TRADING_PRICE = 1000;
        private const int MIN_TRADING_PRICE = 200;
        const int LOOKBACK = 50;
        private const string EXCHANGE_NAME = "ALPACA";
        private const double RISK_PER_TRADE_PCT = 0.02; // 2% risk per trade
        private const double MIN_RISK_REWARD_RATIO = 1.5; // Minimum 1.5:1 reward to risk
        
        private List<string> _activeTrades;
        private readonly Dictionary<string, DateTime> _entryTimestamps = new();
        private Trader.Exchanges.AlpacaExchange _alpacaTrader;
        private readonly Dictionary<string, bool> _pendingSellSignals = new();
        private readonly Dictionary<string, double> _volatilityAdjustments = new();
        private MarketRegime _currentMarketRegime = MarketRegime.Unknown;
        private DateTime _lastRegimeCheck = DateTime.MinValue;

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
            
            // Get all candles (newest first from database)
            var allDataRaw = candlestickDao.GetAllOrderedByInsert("DESC", EXCHANGE_NAME, 2);
            
            // CRITICAL: Sort by DateTimeOpen ascending for proper chronological order
            // This ensures oldest candles come first, newest last for technical analysis
            var allData = allDataRaw.OrderBy(c => c.DateTimeOpen).ToList();
            
            Console.WriteLine($"[DATA] Processing {allData.Count} candles from {allData.FirstOrDefault()?.DateTimeOpen:HH:mm} to {allData.LastOrDefault()?.DateTimeOpen:HH:mm}");

            // Check market regime every 5 minutes
            if (DateTime.Now - _lastRegimeCheck > TimeSpan.FromMinutes(5)) {
                _currentMarketRegime = DetectMarketRegime(allData);
                _lastRegimeCheck = DateTime.Now;
                Console.WriteLine($"[REGIME] Current market regime: {_currentMarketRegime}");
            }

            // Note: Manual operation from 6:30am-12pm, no automatic timing validation needed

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

            // Build features with proper chronological ordering
            string json = Trader.OpenAi.FeatureRequestBuilder.BuildJson(eligibleData);
            
            // Log feature building results
            var featBySym = Newtonsoft.Json.JsonConvert
                .DeserializeObject<System.Collections.Generic.Dictionary<string, FeatureSnapshot>>(
                    json
                ) ?? new System.Collections.Generic.Dictionary<string, FeatureSnapshot>(System.StringComparer.OrdinalIgnoreCase);
            
            Console.WriteLine($"[FEATURES] Built features for {featBySym.Count} symbols");
            
            var response = AI.GetBuysAsync(json).Result;
            var decisions = Trader.OpenAi.CandleRequestBuilder.BuyDecisionParser.Parse(response);
            
            Console.WriteLine($"[AI] Received {decisions.Count} initial decisions from AI");

            // Apply market regime-based filtering
            decisions = decisions
                .Where(d => {
                    if (d == null || string.IsNullOrWhiteSpace(d.Symbol)) return false;
                    if (!featBySym.TryGetValue(d.Symbol, out var f) || f == null) return false;

                    // Base filters
                    if (f.BodyRatio <= 0.60 && f.VolZ50 >= 1.00 && d.Confidence >= 0.60) {
                        // Market regime adjustments
                        switch (_currentMarketRegime) {
                            case MarketRegime.Trending:
                                // Prefer momentum setups in trending markets
                                return d.Confidence >= 0.65;
                            case MarketRegime.Ranging:
                                // More conservative in ranging markets
                                return d.Confidence >= 0.70 && f.VolZ50 >= 1.5;
                            case MarketRegime.HighVolatility:
                                // Reduce position sizes in high volatility
                                return d.Confidence >= 0.75;
                            case MarketRegime.LowVolatility:
                                // More aggressive in low volatility
                                return d.Confidence >= 0.60;
                            default:
                                return d.Confidence >= 0.65;
                        }
                    }
                    return false;
                })
                .ToList();

            Console.WriteLine($"[FILTERED] {decisions.Count} decisions passed market regime filters");

            foreach (var decision in decisions) {
                if (!ValidateQuote(decision.Symbol, out double ask, out double bid)) continue;
                
                // Get ATR for dynamic position sizing and stop calculation
                var symbolData = allData.Where(c => c.Symbol != null && c.Symbol.Equals(decision.Symbol, StringComparison.OrdinalIgnoreCase))
                                       .OrderByDescending(c => c.DateTimeClose)
                                       .Take(20)
                                       .ToList();
                
                if (symbolData.Count < 10) continue; // Need sufficient data for ATR
                
                double atr = CalculateATR(symbolData, 14);
                if (atr <= 0) continue;
                
                // Dynamic position sizing based on ATR and confidence
                double volatilityAdjustment = Math.Max(0.5, Math.Min(2.0, 1.0 / (atr / ask))); // Lower ATR = higher position
                double confidenceAdjustment = Math.Max(0.5, decision.Confidence);
                double adjustedTradingPrice = BASE_TRADING_PRICE * volatilityAdjustment * confidenceAdjustment;
                adjustedTradingPrice = Math.Max(MIN_TRADING_PRICE, Math.Min(MAX_TRADING_PRICE, adjustedTradingPrice));
                
                var rawShares = adjustedTradingPrice / ask;
                var shares = Math.Floor(rawShares);
                if (shares < 1) continue;

                // Calculate dynamic stop and target based on ATR
                double atrStopDistance = atr * 1.5; // 1.5x ATR stop
                double atrTargetDistance = atrStopDistance * MIN_RISK_REWARD_RATIO; // Risk-reward ratio
                
                double stopLoss = ask - atrStopDistance;
                double takeProfit = ask + atrTargetDistance;
                
                // Ensure minimum risk-reward ratio
                double riskRewardRatio = (takeProfit - ask) / (ask - stopLoss);
                if (riskRewardRatio < MIN_RISK_REWARD_RATIO) {
                    takeProfit = ask + (ask - stopLoss) * MIN_RISK_REWARD_RATIO;
                }

                // Execute (sync as requested)
                var alpacaTrade = _alpacaTrader.ExecuteTradeAsync(decision.Symbol, shares.ToDecimal(), true).Result;
                if (alpacaTrade == null) continue;

                var purchasedPrice = alpacaTrade.AverageFillPrice?.ToDouble() ?? 0;
                var filledQuantity = alpacaTrade.FilledQuantity;
                if (purchasedPrice <= 0 || filledQuantity <= 0) continue;

                Console.WriteLine($"[BUY] {decision.Symbol} at {purchasedPrice:F2} (Size: ${adjustedTradingPrice:F0}, ATR: {atr:F4})");

                var tradeTO = TradeTO.New(
                    EXCHANGE_NAME, decision.Symbol,
                    stopLoss, takeProfit, purchasedPrice, 0, "OPEN", 0, decision.Symbol, 0,
                    0, 0, 0, 0, 0,
                    bid, ask, 0, 0, 0,
                    filledQuantity.ToDouble(), DateTime.Now, ask, 0, decision.Reason, decision.Confidence
                );

                dao.Insert(tradeTO);
                _entryTimestamps[decision.Symbol] = DateTime.Now;
                _activeTrades.Add(decision.Symbol);
                _volatilityAdjustments[decision.Symbol] = volatilityAdjustment;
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
            // Use persisted SL/TP from trade entry
            double stop = trade.StopLoss;
            double take = trade.TakeProfit;
            
            var symbolData = allData.Where(c => c.Symbol != null && c.Symbol.Equals(trade.Symbol, StringComparison.OrdinalIgnoreCase))
                                   .OrderByDescending(c => c.DateTimeClose)
                                   .Take(20)
                                   .ToList();
            
            var last = symbolData.FirstOrDefault();
            if (last == null) return false;

            var isRed = IsRed(last);
            
            // 1) Hard stop loss
            if (currentBid <= stop) {
                Console.WriteLine($"[STOP] {trade.Symbol} hit stop loss at {currentBid:F2}");
                return true;
            }

            // 2) Take profit
            if (currentBid >= take) {
                Console.WriteLine($"[PROFIT] {trade.Symbol} hit take profit at {currentBid:F2}");
                return true;
            }

            // 3) Trailing stop (if price moved favorably)
            if (currentBid > trade.PurchasePrice * 1.003) { // 0.3% profit
                double trailingStop = trade.PurchasePrice * 1.001; // Trail to breakeven + 0.1%
                if (currentBid <= trailingStop) {
                    Console.WriteLine($"[TRAIL] {trade.Symbol} hit trailing stop at {currentBid:F2}");
                    return true;
                }
            }

            // 4) Time-based exit (failsafe)
            var heldMinutes = (DateTime.Now - (trade.PurchaseDate ?? DateTime.Now)).TotalMinutes;
            if (heldMinutes >= 15) { // Extended to 15 minutes for ATR-based trades
                Console.WriteLine($"[TIME] {trade.Symbol} time-based exit after {heldMinutes:F1} minutes");
                return true;
            }

            // 5) Momentum reversal (if price starts moving against us significantly)
            if (currentBid < trade.PurchasePrice * 0.998 && isRed) { // -0.2% and red candle
                Console.WriteLine($"[MOMENTUM] {trade.Symbol} momentum reversal at {currentBid:F2}");
                return true;
            }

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

        private MarketRegime DetectMarketRegime(List<CandlestickTO> allData) {
            if (allData.Count < 100) return MarketRegime.Unknown;

            // Get recent data for analysis (last 30 minutes)
            var recentData = allData.Take(30).ToList();
            if (recentData.Count < 20) return MarketRegime.Unknown;

            // Calculate average volatility (ATR)
            double avgATR = 0;
            int atrCount = 0;
            foreach (var symbol in recentData.GroupBy(c => c.Symbol).Take(10)) {
                var symbolData = symbol.OrderByDescending(c => c.DateTimeClose).Take(20).ToList();
                if (symbolData.Count >= 10) {
                    avgATR += CalculateATR(symbolData, 14);
                    atrCount++;
                }
            }
            
            if (atrCount == 0) return MarketRegime.Unknown;
            avgATR /= atrCount;

            // Calculate trend strength using price action
            var closes = recentData.Select(c => c.Closing).ToArray();
            double priceChange = closes[0] - closes[closes.Length - 1];
            double priceRange = closes.Max() - closes.Min();
            
            // Simple trend detection
            bool isTrending = Math.Abs(priceChange) / priceRange > 0.3; // 30% of range
            bool isHighVolatility = avgATR > 0.02; // 2% average range
            
            if (isHighVolatility) {
                return MarketRegime.HighVolatility;
            } else if (isTrending) {
                return MarketRegime.Trending;
            } else if (avgATR < 0.005) { // Less than 0.5% average range
                return MarketRegime.LowVolatility;
            } else {
                return MarketRegime.Ranging;
            }
        }

        // Note: Timing validation removed - running manually from 6:30am-12pm Pacific
        // All timing decisions are now manual operator control

        private double CalculateATR(List<CandlestickTO> candles, int period) {
            if (candles.Count < period + 1) return 0;
            
            var trueRanges = new List<double>();
            for (int i = 1; i < candles.Count; i++) {
                var prev = candles[i - 1];
                var curr = candles[i];
                
                double tr1 = curr.High - curr.Low;
                double tr2 = Math.Abs(curr.High - prev.Closing);
                double tr3 = Math.Abs(curr.Low - prev.Closing);
                
                trueRanges.Add(Math.Max(tr1, Math.Max(tr2, tr3)));
            }
            
            // Simple moving average of true ranges
            return trueRanges.TakeLast(period).Average();
        }

        protected override async Task InitializeExchanges(List<Exchanges.Exchange> someExchanges, string aUsername, string aSymbol) {
            someExchanges.Add(await Exchanges.CharlesSchwab.AuthenticateNew(aUsername));
        }
    }
}
