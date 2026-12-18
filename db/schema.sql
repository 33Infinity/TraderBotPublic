-- SQLite schema for the TraderBot database.
--
-- Applied automatically (idempotently) the first time a process opens the
-- database through DataAccessObjects, and by db/import_candles.py.
--
-- Conventions:
--   * Date/times are TEXT in 'YYYY-MM-DD HH:MM:SS' (local time for
--     DateTimeInsert, as GETDATE() was under SQL Server).
--   * Text keys use COLLATE NOCASE so lookups stay case-insensitive, as
--     they were under SQL Server's default collation.
--   * RowId and DateTimeInsert are filled by the database; inserts leave
--     them out.

PRAGMA journal_mode = WAL;

CREATE TABLE IF NOT EXISTS Candlestick (
    RowId                   INTEGER PRIMARY KEY AUTOINCREMENT,
    DateTimeInsert          TEXT    NOT NULL DEFAULT (datetime('now', 'localtime')),
    Exchange                TEXT    COLLATE NOCASE,
    Symbol                  TEXT    COLLATE NOCASE,
    DateTimeOpen            TEXT,
    DateTimeClose           TEXT,
    Opening                 REAL,
    Closing                 REAL,
    Low                     REAL,
    High                    REAL,
    Volume                  REAL,
    Bid                     REAL,
    Ask                     REAL,
    NumberOfTrades          REAL,
    TakerBuyBaseAssetVolume REAL
);
CREATE INDEX IF NOT EXISTS IX_Candlestick_Exchange_Symbol_Open ON Candlestick (Exchange, Symbol, DateTimeOpen);
CREATE INDEX IF NOT EXISTS IX_Candlestick_Exchange_Insert      ON Candlestick (Exchange, DateTimeInsert);

CREATE TABLE IF NOT EXISTS Trade (
    RowId                   INTEGER PRIMARY KEY AUTOINCREMENT,
    DateTimeInsert          TEXT    NOT NULL DEFAULT (datetime('now', 'localtime')),
    Exchange                TEXT    COLLATE NOCASE,
    Symbol                  TEXT    COLLATE NOCASE,
    StopLoss                REAL,
    TakeProfit              REAL,
    PurchasePrice           REAL,
    SellPrice               REAL,
    Status                  TEXT    COLLATE NOCASE,
    CoreSymbol              TEXT    COLLATE NOCASE,
    Profit                  REAL,
    Balance                 REAL,
    Volume                  REAL,
    TotalVolume             REAL,
    High                    REAL,
    TotalHigh               REAL,
    Low                     REAL,
    TotalLow                REAL,
    Bid                     REAL,
    Ask                     REAL,
    PercentRange            REAL,
    TakerBuyBaseAssetVolume REAL,
    Rsi                     REAL,
    Shares                  REAL,
    DateClosed              TEXT,
    PurchaseDate            TEXT,
    QuoteBuyPrice           REAL,
    QuoteSellPrice          REAL,
    BuyReason               TEXT,
    Confidence              REAL
);
CREATE INDEX IF NOT EXISTS IX_Trade_Exchange_Status_Symbol ON Trade (Exchange, Status, Symbol);

CREATE TABLE IF NOT EXISTS TradingPair (
    RowId                   INTEGER PRIMARY KEY AUTOINCREMENT,
    DateTimeInsert          TEXT    NOT NULL DEFAULT (datetime('now', 'localtime')),
    Exchange                TEXT    COLLATE NOCASE,
    Symbol                  TEXT    COLLATE NOCASE,
    LastTradePrice          REAL
);
CREATE INDEX IF NOT EXISTS IX_TradingPair_Exchange ON TradingPair (Exchange, Symbol);

-- Per-exchange credentials for live adapters. Never committed; populate
-- locally only if you run a live adapter.
CREATE TABLE IF NOT EXISTS Auth (
    RowId                   INTEGER PRIMARY KEY AUTOINCREMENT,
    DateTimeInsert          TEXT    NOT NULL DEFAULT (datetime('now', 'localtime')),
    Exchange                TEXT    COLLATE NOCASE,
    Username                TEXT    COLLATE NOCASE,
    ApiKey                  TEXT,
    ApiSecret               TEXT,
    Memo                    TEXT,
    Symbol                  TEXT,
    AccessToken             TEXT,
    RefreshToken            TEXT
);
CREATE INDEX IF NOT EXISTS IX_Auth_Exchange_Username ON Auth (Exchange, Username);
