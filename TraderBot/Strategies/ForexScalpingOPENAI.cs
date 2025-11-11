using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DataAccessObjects;
using DataTransfterObjects;
using Trader.Exchanges;
using Trader.Utils;
using Trader.Models.OpenAi;
using Utilities;
using Newtonsoft.Json;

namespace Trader.Strategies {
    public class ForexScalpingOPENAI : Strategy {
        // Strategy Configuration
        //    private const string EXCHANGE_NAME = "Oanda";
        //    private const string PRIMARY_SYMBOL = "EUR_USD";
        //    private const double RISK_PER_TRADE_USD = 50; // Conservative $50 risk per trade
        //    private const double MIN_RISK_REWARD_RATIO = 2.0; // Minimum 2:1 reward to risk
        //    private const int LOOKBACK_PERIOD = 50; // Bars for technical analysis

        //    // Trading State
        //    private List<string> _activeTrades;
        //    private readonly Dictionary<string, DateTime> _entryTimestamps = new();
        //    private OandaExchange _oanda;

        //    public override Task Start(string aUsername, string aSymbol) {
        //        _activeTrades = new List<string>();
        //        _oanda = new Trader.Exchanges.OandaExchange();

        //        Console.WriteLine($"[FOREX] Starting EUR/USD scalping strategy");
        //        Console.WriteLine($"[FOREX] Risk per trade: ${RISK_PER_TRADE_USD}");
        //        Console.WriteLine($"[FOREX] Unlimited trades per session");

        //        while (true) {
        //            try {
        //                Run();
        //                ThreadingUtil.WaitXSeconds(30); // Check every 30 seconds
        //            }
        //            catch (Exception ex) {
        //                Console.WriteLine($"[ERROR] ForexScalping: {ex.Message}");
        //                ThreadingUtil.WaitXSeconds(5);
        //            }
        //        }
        //    }

        //    private void Run() {
        //        // Check if we're in trading session
        //        var candlestickDao = new CandlestickDAO();
        //        var tradeDao = new TradeDAO();

        //        // Get EUR/USD data in chronological order
        //        var allDataRaw = candlestickDao.GetAllOrderedByInsert("DESC", EXCHANGE_NAME);
        //        var eurUsdData = allDataRaw
        //            .Where(c => c.Symbol == PRIMARY_SYMBOL)
        //            .OrderBy(c => c.DateTimeOpen)
        //            .ToList();

        //        if (eurUsdData.Count < LOOKBACK_PERIOD) {
        //            Console.WriteLine($"[FOREX] Insufficient data: {eurUsdData.Count}/{LOOKBACK_PERIOD} candles");
        //            return;
        //        }

        //        Console.WriteLine($"[FOREX] Processing {eurUsdData.Count} EUR/USD candles");

        //        // Check for new trading opportunities
        //        if (!_activeTrades.Contains(PRIMARY_SYMBOL)) {
        //            CheckForEntry(eurUsdData, tradeDao);
        //        }

        //        // Manage existing trades
        //        ManageExistingTrades(eurUsdData, tradeDao);
        //    }

        //    private void CheckForEntry(List<CandlestickTO> candles, TradeDAO tradeDao) {
        //        var recentCandles = candles.TakeLast(LOOKBACK_PERIOD).ToList();
        //        var currentPrice = recentCandles.Last().Closing;

        //        // Use AI to determine if we should buy
        //        var shouldBuy = ShouldBuyWithAI(recentCandles);

        //        if (shouldBuy) {
        //            // Calculate position size and risk management
        //            var (stopLoss, takeProfit, positionSize) = CalculatePositionSize(recentCandles, currentPrice);

        //            if (positionSize > 0) {
        //                ExecuteBuyOrder(currentPrice, stopLoss, takeProfit, positionSize, tradeDao);
        //            }
        //        }
        //    }

        //    private bool ShouldBuyWithAI(List<CandlestickTO> candles) {
        //        try {
        //            // Build features for AI analysis
        //            var features = BuildForexFeatures(candles);
        //            var json = JsonConvert.SerializeObject(features);

        //            // Call AI for decision
        //            var response = AI.GetForexBuysAsync(json).Result;
        //            var decision = JsonConvert.DeserializeObject<ForexDecision>(response);

        //            Console.WriteLine($"[AI] EUR/USD Decision: {decision?.Action} (Confidence: {decision?.Confidence:F2})");

        //            return decision?.Action == "BUY" && decision.Confidence >= 0.65;
        //        }
        //        catch (Exception ex) {
        //            Console.WriteLine($"[AI ERROR] {ex.Message}");
        //            return false;
        //        }
        //    }

        //    private ForexFeatures BuildForexFeatures(List<CandlestickTO> candles) {
        //        var closes = candles.Select(c => c.Closing).ToArray();
        //        var highs = candles.Select(c => c.High).ToArray();
        //        var lows = candles.Select(c => c.Low).ToArray();
        //        var volumes = candles.Select(c => c.Volume).ToArray();

        //        // Technical indicators
        //        var ema20 = CalculateEMA(closes, 20);
        //        var ema50 = CalculateEMA(closes, 50);
        //        var rsi = CalculateRSI(closes, 14);
        //        var atr = CalculateATR(candles, 14);
        //        var currentPrice = closes.Last();

        //        // Price action analysis
        //        var priceAboveEMA20 = currentPrice > ema20;
        //        var priceAboveEMA50 = currentPrice > ema50;
        //        var ema20AboveEMA50 = ema20 > ema50;
        //        var rsiNotOverbought = rsi < 70;
        //        var rsiNotOversold = rsi > 30;

        //        // Volatility analysis
        //        var recentATR = CalculateATR(candles.TakeLast(10).ToList(), 10);
        //        var avgATR = CalculateATR(candles, 20);
        //        var volatilityRatio = recentATR / avgATR;

        //        // Trend strength
        //        var trendStrength = CalculateTrendStrength(closes);

        //        // Support/Resistance levels
        //        var (supportLevel, resistanceLevel) = CalculateSupportResistance(candles);
        //        var distanceToSupport = (currentPrice - supportLevel) / currentPrice;
        //        var distanceToResistance = (resistanceLevel - currentPrice) / currentPrice;

        //        // Recent momentum
        //        var momentum5 = CalculateMomentum(closes, 5);
        //        var momentum10 = CalculateMomentum(closes, 10);

        //        return new ForexFeatures {
        //            CurrentPrice = currentPrice,
        //            EMA20 = ema20,
        //            EMA50 = ema50,
        //            RSI = rsi,
        //            ATR = atr,
        //            PriceAboveEMA20 = priceAboveEMA20,
        //            PriceAboveEMA50 = priceAboveEMA50,
        //            EMA20AboveEMA50 = ema20AboveEMA50,
        //            RSINotOverbought = rsiNotOverbought,
        //            RSINotOversold = rsiNotOversold,
        //            VolatilityRatio = volatilityRatio,
        //            TrendStrength = trendStrength,
        //            DistanceToSupport = distanceToSupport,
        //            DistanceToResistance = distanceToResistance,
        //            Momentum5 = momentum5,
        //            Momentum10 = momentum10,
        //            RecentVolume = volumes.TakeLast(5).Average(),
        //            AverageVolume = volumes.Average()
        //        };
        //    }

        //    private (double stopLoss, double takeProfit, double positionSize) CalculatePositionSize(
        //        List<CandlestickTO> candles, double currentPrice) {

        //        var atr = CalculateATR(candles, 14);
        //        var pipValue = 0.0001; // EUR/USD pip value

        //        // Dynamic stop loss based on ATR (1.5x ATR)
        //        var stopLossDistance = Math.Max(atr * 1.5, pipValue * 10); // Minimum 10 pips
        //        var stopLoss = currentPrice - stopLossDistance;

        //        // Dynamic take profit (2:1 risk-reward minimum)
        //        var takeProfitDistance = stopLossDistance * MIN_RISK_REWARD_RATIO;
        //        var takeProfit = currentPrice + takeProfitDistance;

        //        // Position sizing based on risk
        //        var riskAmount = RISK_PER_TRADE_USD;
        //        var positionSize = riskAmount / stopLossDistance;

        //        Console.WriteLine($"[RISK] Stop: {stopLoss:F5}, Target: {takeProfit:F5}, Size: {positionSize:F0}");

        //        return (stopLoss, takeProfit, positionSize);
        //    }

        //    private void ExecuteBuyOrder(double entryPrice, double stopLoss, double takeProfit,
        //        double positionSize, TradeDAO tradeDao) {

        //        try {
        //            // Execute the trade
        //            var tradeResponse = _oanda.ExecuteTradeAsync(PRIMARY_SYMBOL, positionSize, true).Result;

        //            //if (tradeResponse != null) {
        //            //    var actualEntryPrice = tradeResponse.AverageFillPrice?.ToDouble() ?? entryPrice;
        //            //    var actualPositionSize = tradeResponse.FilledQuantity;

        //            //    Create trade record
        //            //   var trade = TradeTO.New(
        //            //       EXCHANGE_NAME, PRIMARY_SYMBOL,
        //            //       stopLoss, takeProfit, actualEntryPrice,
        //            //       0, "OPEN", 0, PRIMARY_SYMBOL, 0,
        //            //       0, 0, 0, 0, 0,
        //            //       actualEntryPrice, actualEntryPrice,
        //            //       0, 0, 0,
        //            //       actualPositionSize, DateTime.Now, actualEntryPrice, 0,
        //            //       "AI Forex Scalping", 0.75
        //            //   );

        //            //    tradeDao.Insert(trade);
        //            //    _activeTrades.Add(PRIMARY_SYMBOL);
        //            //    _entryTimestamps[PRIMARY_SYMBOL] = DateTime.Now;

        //            //    Console.WriteLine($"[BUY] EUR/USD @ {actualEntryPrice:F5} (Size: {actualPositionSize:F0})");
        //            //    Console.WriteLine($"[RISK] Stop: {stopLoss:F5}, Target: {takeProfit:F5}");
        //            //}
        //            //else {
        //            //    Console.WriteLine("[ERROR] Failed to execute buy order");
        //            //}
        //        }
        //        catch (Exception ex) {
        //            Console.WriteLine($"[ERROR] ExecuteBuyOrder: {ex.Message}");
        //        }
        //    }

        //    private void ManageExistingTrades(List<CandlestickTO> candles, TradeDAO tradeDao) {
        //        if (!_activeTrades.Contains(PRIMARY_SYMBOL)) return;

        //        var trade = tradeDao.GetByExchangeStatusSymbol(EXCHANGE_NAME, "OPEN", PRIMARY_SYMBOL);
        //        if (trade == null) {
        //            _activeTrades.Remove(PRIMARY_SYMBOL);
        //            return;
        //        }

        //        var currentPrice = candles.Last().Closing;
        //        var shouldExit = ShouldExitTrade(trade, currentPrice, candles);

        //        if (shouldExit) {
        //            ExecuteSellOrder(trade, currentPrice, tradeDao);
        //        }
        //    }

        //    private bool ShouldExitTrade(TradeTO trade, double currentPrice, List<CandlestickTO> candles) {
        //        // 1. Stop loss hit
        //        if (currentPrice <= trade.StopLoss) {
        //            Console.WriteLine($"[STOP] EUR/USD hit stop loss at {currentPrice:F5}");
        //            return true;
        //        }

        //        // 2. Take profit hit
        //        if (currentPrice >= trade.TakeProfit) {
        //            Console.WriteLine($"[PROFIT] EUR/USD hit take profit at {currentPrice:F5}");
        //            return true;
        //        }

        //        // 3. Time-based exit (30 minutes max)
        //        var holdTime = DateTime.Now - (trade.PurchaseDate ?? DateTime.Now);
        //        if (holdTime.TotalMinutes >= 30) {
        //            Console.WriteLine($"[TIME] EUR/USD time-based exit after {holdTime.TotalMinutes:F1} minutes");
        //            return true;
        //        }

        //        // 4. Trailing stop (if profitable)
        //        if (currentPrice > trade.PurchasePrice * 1.002) { // 0.2% profit
        //            var trailingStop = trade.PurchasePrice * 1.001; // Trail to 0.1% profit
        //            if (currentPrice <= trailingStop) {
        //                Console.WriteLine($"[TRAIL] EUR/USD hit trailing stop at {currentPrice:F5}");
        //                return true;
        //            }
        //        }

        //        return false;
        //    }

        //    private void ExecuteSellOrder(TradeTO trade, double currentPrice, TradeDAO tradeDao) {
        //        try {
        //            var tradeResponse = _oanda.ExecuteTradeAsync(PRIMARY_SYMBOL, trade.Shares, false).Result;

        //            //if (tradeResponse != null) {
        //            //    var actualSellPrice = tradeResponse.AverageFillPrice?.ToDouble() ?? currentPrice;
        //            //    var profit = (actualSellPrice - trade.PurchasePrice) * trade.Shares;

        //            //    trade.Status = "CLOSED";
        //            //    trade.DateClosed = DateTime.Now;
        //            //    trade.SellPrice = actualSellPrice;
        //            //    trade.Profit = profit;

        //            //    tradeDao.Update(trade);
        //            //    _activeTrades.Remove(PRIMARY_SYMBOL);

        //            //    Console.WriteLine($"[SELL] EUR/USD @ {actualSellPrice:F5} (Profit: ${profit:F2})");
        //            //}
        //            //else {
        //            //    Console.WriteLine("[ERROR] Failed to execute sell order");
        //            //}
        //        }
        //        catch (Exception ex) {
        //            Console.WriteLine($"[ERROR] ExecuteSellOrder: {ex.Message}");
        //        }
        //    }


        //    // Technical indicator calculations
        //    private double CalculateEMA(double[] prices, int period) {
        //        if (prices.Length < period) return prices.Last();

        //        double multiplier = 2.0 / (period + 1);
        //        double ema = prices.Take(period).Average();

        //        for (int i = period; i < prices.Length; i++) {
        //            ema = (prices[i] * multiplier) + (ema * (1 - multiplier));
        //        }

        //        return ema;
        //    }

        //    private double CalculateRSI(double[] prices, int period) {
        //        if (prices.Length < period + 1) return 50;

        //        var gains = new List<double>();
        //        var losses = new List<double>();

        //        for (int i = 1; i < prices.Length; i++) {
        //            var change = prices[i] - prices[i - 1];
        //            gains.Add(change > 0 ? change : 0);
        //            losses.Add(change < 0 ? -change : 0);
        //        }

        //        var avgGain = gains.TakeLast(period).Average();
        //        var avgLoss = losses.TakeLast(period).Average();

        //        if (avgLoss == 0) return 100;

        //        var rs = avgGain / avgLoss;
        //        return 100 - (100 / (1 + rs));
        //    }

        //    private double CalculateATR(List<CandlestickTO> candles, int period) {
        //        if (candles.Count < period + 1) return 0;

        //        var trueRanges = new List<double>();
        //        for (int i = 1; i < candles.Count; i++) {
        //            var prev = candles[i - 1];
        //            var curr = candles[i];

        //            var tr1 = curr.High - curr.Low;
        //            var tr2 = Math.Abs(curr.High - prev.Closing);
        //            var tr3 = Math.Abs(curr.Low - prev.Closing);

        //            trueRanges.Add(Math.Max(tr1, Math.Max(tr2, tr3)));
        //        }

        //        return trueRanges.TakeLast(period).Average();
        //    }

        //    private double CalculateTrendStrength(double[] prices) {
        //        if (prices.Length < 20) return 0;

        //        var recent = prices.TakeLast(10).Average();
        //        var older = prices.Take(10).Average();

        //        return (recent - older) / older;
        //    }

        //    private (double support, double resistance) CalculateSupportResistance(List<CandlestickTO> candles) {
        //        var recent = candles.TakeLast(20);
        //        var support = recent.Min(c => c.Low);
        //        var resistance = recent.Max(c => c.High);

        //        return (support, resistance);
        //    }

        //    private double CalculateMomentum(double[] prices, int period) {
        //        if (prices.Length < period + 1) return 0;

        //        var current = prices.Last();
        //        var past = prices[prices.Length - period - 1];

        //        return (current - past) / past;
        //    }

        //    protected override async Task InitializeExchanges(List<Exchanges.Exchange> someExchanges, string aUsername, string aSymbol) {
        //        someExchanges.Add(await Exchanges.OandaExchange.AuthenticateNew(aUsername));
        //    }
        //}

        //// Data classes for AI communication
        //public class ForexFeatures {
        //    public double CurrentPrice { get; set; }
        //    public double EMA20 { get; set; }
        //    public double EMA50 { get; set; }
        //    public double RSI { get; set; }
        //    public double ATR { get; set; }
        //    public bool PriceAboveEMA20 { get; set; }
        //    public bool PriceAboveEMA50 { get; set; }
        //    public bool EMA20AboveEMA50 { get; set; }
        //    public bool RSINotOverbought { get; set; }
        //    public bool RSINotOversold { get; set; }
        //    public double VolatilityRatio { get; set; }
        //    public double TrendStrength { get; set; }
        //    public double DistanceToSupport { get; set; }
        //    public double DistanceToResistance { get; set; }
        //    public double Momentum5 { get; set; }
        //    public double Momentum10 { get; set; }
        //    public double RecentVolume { get; set; }
        //    public double AverageVolume { get; set; }
        //}

        //public class ForexDecision {
        //    public string Action { get; set; } = "";
        //    public double Confidence { get; set; }
        //    public string Reason { get; set; } = "";
        //}
    }
}