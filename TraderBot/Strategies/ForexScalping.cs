using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using DataAccessObjects;
using DataTransfterObjects;
using Trader.Exchanges;
using Utilities;

namespace Trader.Strategies
{
    public class ForexScalping : Strategy
    {
        private const string ExchangeName = "Oanda";

        // ---- bbbreak_20_2.5 (60-min Bollinger breakout) ----
        private const int BandLength = 20;
        private const double BandDeviationMultiplier = 2.5;  // was 2.0
        private const double StopPips = 8;                   // hard stop
        private const double TrailPips = 6;                  // trailing stop (the binding exit)
        private const double MaxSpreadPips = 2;              // skip entries above this
        private const int MinHoldBars = 2;                   // bars before a band-re-entry (signal) exit
        private const int MinCandles = 60;                   // need 20 for the band + buffer
        private const double PositionUnits = 10000;

        // H1 bars: a bar's close is deterministically its open + the bar duration.
        // We derive close from open rather than trusting CandlestickTO.DateTimeClose,
        // which GetCandlesAsync doesn't set on the object (the DAO may not hydrate it).
        private static readonly TimeSpan BarDuration = TimeSpan.FromHours(1);

        // Freshness: don't act on the latest bar if it closed longer than this ago
        // (stale data / bot was down). 10 min tolerates candle-fetch lag + the 120s loop
        // so a slightly-late bar still gets one valid shot. Candle times are LOCAL.
        private static readonly TimeSpan MaxCandleAge = TimeSpan.FromMinutes(10);

        private readonly object _sync = new();
        private readonly Dictionary<string, PositionInfo> _positions = new();
        private readonly Dictionary<string, DateTime> _lastBarOpen = new();   // new-bar detection
        private const double MaxEntryDriftPips = 8;

        private OandaExchange _oanda;
        private TradeDAO _tradeDao;

        private enum TradeDirection { Long, Short }

        private sealed class PositionInfo
        {
            public double EntryPrice { get; init; }
            public double StopLoss { get; set; }
            public double TakeProfit { get; set; }
            public double Units { get; init; }
            public DateTime EnteredAt { get; init; }
            public TradeTO Trade { get; init; }
            public string Symbol { get; init; }
            public TradeDirection Direction { get; init; }
            public double BestPrice { get; set; }   // trailing-stop peak/trough
            public int BarsHeld { get; set; }
        }

        public override Task Start(string aUsername, string aSymbol)
        {
            _oanda = new OandaExchange();
            _tradeDao = new TradeDAO();


            // Spec pairs: tight-spread majors only (JPY-crosses / USD_MXN excluded — too wide).
            var symbols = new[] { "EUR_USD", // Euro / US Dollar
            "GBP_USD", // British Pound / US Dollar
            "USD_JPY", // US Dollar / Japanese Yen
            "USD_CHF", // US Dollar / Swiss Franc
            "AUD_USD", // Australian Dollar / US Dollar
            "USD_CAD", // US Dollar / Canadian Dollar
            "NZD_USD", // New Zealand Dollar / US Dollar
            "EUR_JPY", // Euro / Japanese Yen
            "GBP_JPY", // British Pound / Japanese Yen
            "USD_MXN" }; // US Dollar / Mexican Peso };

            while (true)
            {
                foreach (var symbol in symbols)
                {
                    try { Run(symbol); }
                    catch (Exception ex) { Console.WriteLine($"[ERROR] {symbol}: {ex.Message}"); }
                }
                ThreadingUtil.WaitXSeconds(60);
            }
        }

        private void Run(string symbol)
        {
            var candlestickDao = new CandlestickDAO();

            var data = candlestickDao
                .GetAllOrderedByInsert("DESC", ExchangeName, 2)
                .Where(c => c.Symbol == symbol)
                .OrderBy(c => c.DateTimeOpen)
                .ToList();

            if (data.Count < MinCandles)
            {
                Console.WriteLine($"[FOREX] {symbol}: insufficient data {data.Count}/{MinCandles}");
                return;
            }

            var recent = data.TakeLast(MinCandles).ToList();
            var last = recent[^1];

            //get bottom resistance line
        }

        private void EnsureOpenPositionState(string symbol)
        {
            if (_positions.TryGetValue(symbol, out var existing) && existing != null) return;

            var trade = _tradeDao.GetByExchangeStatusSymbol(ExchangeName, "OPEN", symbol);
            if (trade == null) return;

            var direction = trade.Shares >= 0 ? TradeDirection.Long : TradeDirection.Short;

            _positions[symbol] = new PositionInfo
            {
                EntryPrice = trade.PurchasePrice,
                StopLoss = trade.StopLoss,
                TakeProfit = trade.TakeProfit,
                Units = Math.Abs(trade.Shares),
                EnteredAt = trade.PurchaseDate ?? DateTime.UtcNow,
                Trade = trade,
                Symbol = symbol,
                Direction = direction,
                BestPrice = trade.PurchasePrice,   // trail restarts from entry on resume (safe)
                BarsHeld = 0
            };

            Console.WriteLine($"[FOREX] {symbol}: resumed {direction} position at {trade.PurchasePrice:F5}");
        }

        private void TryEnterBreakout(string symbol, List<CandlestickTO> candles, double upper, double lower)
        {
            var last = candles[^1];
            var pip = PipSize(symbol);

            // --- Live price/spread gate (execution safety, NOT a new signal) ---
            var live = _oanda.GetCurrentPriceAsync(symbol).Result;
            if (live == null)
            {
                Console.WriteLine($"[FOREX] {symbol}: no live price, skipping entry");
                return;
            }

            // Gate on TOP-OF-BOOK spread — matches the backtest. Closeout on this demo book is 2–8x wider.
            var spreadPips = (live.RawAsk - live.RawBid) / pip;
            if (spreadPips > MaxSpreadPips)
            {
                Console.WriteLine($"[FOREX] {symbol}: spread {spreadPips:F1}p > {MaxSpreadPips}, skipping");
                return;
            }

            var liveMid = (live.RawAsk + live.RawBid) / 2.0;
            var driftPips = Math.Abs(liveMid - last.Closing) / pip;
            if (driftPips > MaxEntryDriftPips)
            {
                Console.WriteLine($"[FOREX] {symbol}: live {liveMid:F5} drifted {driftPips:F1}p from close {last.Closing:F5} — skipping");
                return;
            }

            // Signal is unchanged: breakout is still decided by the completed bar's close vs. the band.
            if (last.Closing > upper)
            {
                var pos = ExecuteOrder(symbol, live.RawAsk, TradeDirection.Long, pip);
                if (pos != null) { _positions[symbol] = pos; Console.WriteLine($"[FOREX] {symbol}: LONG breakout close={last.Closing:F5} upper={upper:F5}"); }
            }
            else if (last.Closing < lower)
            {
                var pos = ExecuteOrder(symbol, live.RawBid, TradeDirection.Short, pip);
                if (pos != null) { _positions[symbol] = pos; Console.WriteLine($"[FOREX] {symbol}: SHORT breakout close={last.Closing:F5} lower={lower:F5}"); }
            }
        }

        private PositionInfo ExecuteOrder(string symbol, double entryPrice, TradeDirection direction, double pip)
        {
            try
            {
                bool isBuy = direction == TradeDirection.Long;

                // Broker-enforced protection: OANDA attaches the 8-pip hard stop + 6-pip trailing
                // stop on fill, so they trigger intrabar regardless of the bot loop.
                var slDistance = StopPips * pip;
                var trailDistance = TrailPips * pip;
                var tradeResponse = _oanda.ExecuteTradeAsync(symbol, PositionUnits, isBuy, slDistance, trailDistance).Result;
                if (tradeResponse == null) { Console.WriteLine($"[FOREX] {symbol}: order rejected"); return null; }

                var fill = tradeResponse.orderFillTransaction;
                var executedPrice = ParseDouble(fill?.price, entryPrice);
                var executedUnits = Math.Abs(ParseDouble(fill?.units, PositionUnits));
                var now = DateTime.UtcNow;

                var stopLoss = isBuy ? executedPrice - StopPips * pip : executedPrice + StopPips * pip;
                var signedShares = isBuy ? executedUnits : -executedUnits;

                var trade = TradeTO.New(
                    ExchangeName, symbol,
                    stopLoss, 0, executedPrice, 0, "OPEN", 0, symbol, 0,
                    0, 0, 0, 0, 0,
                    executedPrice, executedPrice, 0, 0, 0,
                    signedShares, now, executedPrice, 0,
                    $"Bollinger breakout ({direction})", 0.62
                );
                _tradeDao.Insert(trade);

                Console.WriteLine($"[FOREX] {direction} {symbol} @ {executedPrice:F5} | SL {stopLoss:F5} | trail {TrailPips}p (broker-enforced)");

                return new PositionInfo
                {
                    EntryPrice = executedPrice,
                    StopLoss = stopLoss,
                    TakeProfit = 0,           // no fixed target — trailing stop only
                    Units = executedUnits,
                    EnteredAt = now,
                    Trade = trade,
                    Symbol = symbol,
                    Direction = direction,
                    BestPrice = executedPrice,
                    BarsHeld = 0
                };
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] {symbol} ExecuteOrder: {ex.Message}");
                return null;
            }
        }

        private void ManageOpenPosition(string symbol, List<CandlestickTO> candles, PositionInfo position, double upper, double lower)
        {
            var last = candles[^1];
            var pip = PipSize(symbol);
            position.BarsHeld++;

            // NOTE: the 8-pip hard stop and 6-pip trail are now enforced BROKER-SIDE (intrabar).
            // This bar-close logic is a backstop + the signal (band re-entry) exit only.
            if (position.Direction == TradeDirection.Long)
            {
                position.BestPrice = Math.Max(position.BestPrice, last.High);
                var hardStop = position.EntryPrice - StopPips * pip;
                var trailStop = position.BestPrice - TrailPips * pip;
                var stopLevel = Math.Max(hardStop, trailStop);   // higher one binds for a long

                if (last.Low <= stopLevel)
                {
                    ExitPosition(symbol, stopLevel, trailStop >= hardStop ? "TRAIL" : "STOP", position);
                    return;
                }
                if (position.BarsHeld >= MinHoldBars && last.Closing < upper)   // back inside band
                    ExitPosition(symbol, last.Closing, "SIGNAL", position);
            }
            else
            {
                position.BestPrice = Math.Min(position.BestPrice, last.Low);
                var hardStop = position.EntryPrice + StopPips * pip;
                var trailStop = position.BestPrice + TrailPips * pip;
                var stopLevel = Math.Min(hardStop, trailStop);   // lower one binds for a short

                if (last.High >= stopLevel)
                {
                    ExitPosition(symbol, stopLevel, trailStop <= hardStop ? "TRAIL" : "STOP", position);
                    return;
                }
                if (position.BarsHeld >= MinHoldBars && last.Closing > lower)
                    ExitPosition(symbol, last.Closing, "SIGNAL", position);
            }
        }

        private void ExitPosition(string symbol, double price, string reason, PositionInfo position)
        {
            try
            {
                bool isBuyToClose = position.Direction == TradeDirection.Short;
                // Closing order carries no stops (defaults null → bare market order).
                var response = _oanda.ExecuteTradeAsync(symbol, position.Units, isBuyToClose).Result;
                var fill = response?.orderFillTransaction;
                var executedPrice = ParseDouble(fill?.price, price);
                var pip = PipSize(symbol);

                double profit, profitPips;
                if (position.Direction == TradeDirection.Long)
                {
                    profit = (executedPrice - position.EntryPrice) * position.Units;
                    profitPips = (executedPrice - position.EntryPrice) / pip;
                }
                else
                {
                    profit = (position.EntryPrice - executedPrice) * position.Units;
                    profitPips = (position.EntryPrice - executedPrice) / pip;
                }

                var trade = _tradeDao.GetByExchangeStatusSymbol(ExchangeName, "OPEN", symbol);
                if (trade != null)
                {
                    trade.Status = "CLOSED";
                    trade.DateClosed = DateTime.UtcNow;
                    trade.SellPrice = executedPrice;
                    trade.QuoteSellPrice = executedPrice;
                    trade.Profit = profit;
                    trade.StopLoss = position.StopLoss;
                    trade.TakeProfit = position.TakeProfit;
                    _tradeDao.Update(trade);
                }

                Console.WriteLine($"[FOREX] EXIT {symbol} @ {executedPrice:F5} ({reason}) | Δ {profitPips:F1} pips");
                _positions[symbol] = null;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[ERROR] {symbol} ExitPosition: {ex.Message}");
            }
        }

        // Broker-side SL/trailing stop already closed the position intrabar. Sync local state
        // instead of firing another market order (which would open an opposite position).
        private void ReconcileBrokerClosed(string symbol, PositionInfo position)
        {
            var trade = _tradeDao.GetByExchangeStatusSymbol(ExchangeName, "OPEN", symbol);
            if (trade != null)
            {
                trade.Status = "CLOSED";
                trade.DateClosed = DateTime.UtcNow;
                // NOTE: exact stop-fill price/P&L not known here without querying the closing
                // transaction — record best-available; refine later if accurate P&L matters.
                _tradeDao.Update(trade);
            }
            _positions[symbol] = null;
            Console.WriteLine($"[FOREX] {symbol}: broker stop/trail closed the position — reconciled to CLOSED");
        }

        private static double PipSize(string symbol) =>
            symbol.EndsWith("_JPY", StringComparison.OrdinalIgnoreCase) ? 0.01 : 0.0001;

        private static double StandardDeviation(double[] values)
        {
            if (values == null || values.Length == 0) return 0;
            var avg = values.Average();
            var variance = values.Select(v => Math.Pow(v - avg, 2)).Average();
            return Math.Sqrt(variance);
        }

        private static double ParseDouble(string value, double fallback) =>
            double.TryParse(value, out var parsed) ? parsed : fallback;

        protected override async Task InitializeExchanges(List<Exchanges.Exchange> someExchanges, string aUsername, string aSymbol)
        {
            someExchanges.Add(await Exchanges.OandaExchange.AuthenticateNew(aUsername));
        }
    }
}