using DataAccessObjects;
using DataTransfterObjects;
using Microsoft.Data.Sqlite;

namespace TraderTests.Tests
{
    /// <summary>
    /// Exercises the data-access layer against a real, throwaway SQLite file.
    /// TRADER_DB_PATH is process-wide, so these tests must not run in parallel.
    /// </summary>
    [TestClass]
    [DoNotParallelize]
    public class DataAccessTests
    {
        private static readonly DateTime T0 = new(2026, 7, 23, 20, 0, 0);
        private string _dbPath = "";

        [TestInitialize]
        public void UseFreshDatabase()
        {
            _dbPath = Path.Combine(Path.GetTempPath(), $"trader-test-{Guid.NewGuid():N}.db");
            Environment.SetEnvironmentVariable(DataAccessObject.DB_PATH_VARIABLE, _dbPath);
        }

        [TestCleanup]
        public void DeleteDatabase()
        {
            Environment.SetEnvironmentVariable(DataAccessObject.DB_PATH_VARIABLE, null);
            SqliteConnection.ClearAllPools();
            foreach (var suffix in new[] { "", "-wal", "-shm" })
                File.Delete(_dbPath + suffix);
        }

        private static CandlestickTO Candle(string symbol, DateTime open, double close) =>
            CandlestickTO.New("Oanda", symbol, open, open.AddMinutes(1), close, close, close, close,
                10, close - 0.0001, close + 0.0001, 1, 0);

        private static void InsertMinuteCandles(CandlestickDAO dao, string symbol, int count, double basePrice)
        {
            for (var i = 0; i < count; i++)
                dao.Insert(Candle(symbol, T0.AddMinutes(i), basePrice + i / 1000.0));
        }

        /// <summary>Runs raw SQL, for setting up rows the DAOs cannot express (e.g. old insert times).</summary>
        private sealed class RawSql : DataAccessObject
        {
            public void Execute(string sql) => DoTransaction(sql, new List<Parameter>());
        }

        [TestMethod]
        public void DatabasePath_UsesEnvironmentOverride()
        {
            Assert.AreEqual(Path.GetFullPath(_dbPath), DataAccessObject.DatabasePath);
        }

        [TestMethod]
        public void GetLatestByExchangeSymbol_ReturnsNewestCandleForThatSymbol()
        {
            var dao = new CandlestickDAO();
            InsertMinuteCandles(dao, "EUR_USD", 5, 1.10);
            dao.Insert(Candle("GBP_USD", T0.AddMinutes(10), 1.30));

            var latest = dao.GetLatestByExchangeSymbol("Oanda", "EUR_USD");

            Assert.IsNotNull(latest);
            Assert.AreEqual(T0.AddMinutes(4), latest.DateTimeOpen);
            Assert.AreEqual(1.104, latest.Closing, 1e-9);
        }

        [TestMethod]
        public void GetByExchangeSymbol_AcceptsIsoAndCultureDates_AndIgnoresCase()
        {
            var dao = new CandlestickDAO();
            InsertMinuteCandles(dao, "EUR_USD", 5, 1.10);
            var expected = new[] { T0.AddMinutes(2), T0.AddMinutes(3), T0.AddMinutes(4) };

            var fromIso = dao.GetByExchangeSymbol("oanda", "eur_usd", T0.AddMinutes(2).ToString("yyyy-MM-ddTHH:mm:ss"));
            var fromCulture = dao.GetByExchangeSymbol("Oanda", "EUR_USD", T0.AddMinutes(2).ToString());

            CollectionAssert.AreEqual(expected, fromIso.Select(c => c.DateTimeOpen).ToArray());
            CollectionAssert.AreEqual(expected, fromCulture.Select(c => c.DateTimeOpen).ToArray());
        }

        [TestMethod]
        public void GetByExchangeSymbolDateTimeOpen_FindsExactCandle()
        {
            var dao = new CandlestickDAO();
            InsertMinuteCandles(dao, "EUR_USD", 3, 1.10);

            var found = dao.GetByExchangeSymbolDateTimeOpen("Oanda", "EUR_USD", T0.AddMinutes(1).ToString("o"));
            var missing = dao.GetByExchangeSymbolDateTimeOpen("Oanda", "EUR_USD", T0.AddMinutes(9).ToString("o"));

            Assert.IsNotNull(found);
            Assert.AreEqual(1.101, found.Closing, 1e-9);
            Assert.IsNull(missing);
        }

        [TestMethod]
        public void GetPriorToDateByExchange_ComparesChronologically()
        {
            var dao = new CandlestickDAO();
            InsertMinuteCandles(dao, "EUR_USD", 5, 1.10);

            var prior = dao.GetPriorToDateByExchange("Oanda", T0.AddMinutes(1));

            Assert.HasCount(2, prior);
        }

        [TestMethod]
        public void GetTopX_ReturnsNewestXPerSymbol()
        {
            var dao = new CandlestickDAO();
            InsertMinuteCandles(dao, "EUR_USD", 4, 1.10);
            InsertMinuteCandles(dao, "GBP_USD", 4, 1.30);

            var top = dao.GetTopX(2);
            var gbpOnly = dao.GetTopX(3, "GBP_USD");

            Assert.HasCount(4, top);
            foreach (var symbol in new[] { "EUR_USD", "GBP_USD" })
            {
                CollectionAssert.AreEqual(new[] { T0.AddMinutes(3), T0.AddMinutes(2) },
                    top.Where(c => c.Symbol == symbol).Select(c => c.DateTimeOpen).ToArray());
            }
            Assert.HasCount(3, gbpOnly);
            Assert.IsTrue(gbpOnly.All(c => c.Symbol == "GBP_USD"));
        }

        [TestMethod]
        public void GetAllOrderedByInsert_OnlyReturnsRecentlyInsertedRows()
        {
            var dao = new CandlestickDAO();
            dao.Insert(Candle("EUR_USD", T0, 1.10)); // DateTimeInsert defaults to now
            new RawSql().Execute(
                "INSERT INTO Candlestick (DateTimeInsert, Exchange, Symbol, DateTimeOpen, DateTimeClose, Closing) " +
                "VALUES (datetime('now', 'localtime', '-3 hours'), 'Oanda', 'GBP_USD', '2026-01-01 00:00:00', '2026-01-01 00:01:00', 1.3)");

            Assert.HasCount(1, dao.GetAllOrderedByInsert("DESC", "Oanda", 2));
            Assert.HasCount(2, dao.GetAllOrderedByInsert("DESC", "Oanda", 4));
            Assert.HasCount(1, dao.GetAllOrderedByInsertMinutes("DESC", "Oanda", 60));
        }

        [TestMethod]
        public void Trade_RoundTripsThroughInsertUpdateAndQueries()
        {
            var dao = new TradeDAO();
            var purchased = new DateTime(2026, 7, 23, 14, 30, 0);
            dao.Insert(TradeTO.New("Oanda", "EUR_USD", 1.09, 1.12, 1.10, 0, "OPEN", 0, "USD",
                0, 0, 0, 0, 0, 0, 1.0999, 1.1001, 0, 0, 55, 1000, purchased, 1.1001, 0, "breakout", 0.8));

            var open = dao.GetByExchangeStatus("Oanda", "OPEN");
            Assert.HasCount(1, open);
            var trade = open[0];
            Assert.AreEqual("breakout", trade.BuyReason);
            Assert.AreEqual(purchased, trade.PurchaseDate);

            trade.Status = "CLOSED";
            trade.SellPrice = 1.115;
            dao.Update(trade);

            Assert.IsEmpty(dao.GetByExchangeStatus("Oanda", "OPEN"));
            var closed = dao.GetByExchangeStatusSymbol("Oanda", "closed", "EUR_USD");
            Assert.IsNotNull(closed);
            Assert.AreEqual(1.115, closed.SellPrice, 1e-9);
            Assert.HasCount(1, dao.GetByExchangeSymbol("Oanda", "EUR_USD", purchased.AddDays(-1)));
            Assert.IsEmpty(dao.GetByExchangeSymbol("Oanda", "EUR_USD", purchased.AddDays(1)));
        }

        [TestMethod]
        public void TradingPair_LookupIgnoresCase_AndKeepsDecimalPrice()
        {
            var dao = new TradingPairDAO();
            dao.Insert(TradingPairTO.New(null, "Oanda", "EUR_USD", 1.1050m));

            var pair = dao.GetByExchangeSymbol("OANDA", "eur_usd");

            Assert.IsNotNull(pair);
            Assert.AreEqual(1.105m, pair.LastTradePrice);
        }
    }
}
