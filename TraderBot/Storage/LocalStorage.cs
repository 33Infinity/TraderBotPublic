using System;
using System.IO;
using Trader.Models;
using SQLite;
using Trader.Models.Binance;
using Trader.Models.Bitmart;
using Trader.Models.CEXIO;
using Trader.Models.Coinbase;
using Trader.Models.CoinbasePro;
using Trader.Models.CoinbasePro.Public;
using Action = Trader.Models.Action;

namespace Trader.Storage {
    public class LocalStorage {
        private static SQLiteConnection Db;
        private static readonly string DbPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CryptoBot.db3");
        public static SQLiteConnection Database {
            get {
                if (Db != null) return Db;
                Db = new SQLiteConnection(DbPath);
                //Base Tables
                Db.CreateTable<MemCache>();
                Db.CreateTable<Transfer>();
                Db.CreateTable<Conversion>();
                Db.CreateTable<Action>();
                Db.CreateTable<Triangle>();
                Db.CreateTable<Trade>();

                //Binance Tables
                Db.CreateTable<BinanceAuth>();
                Db.CreateTable<BinanceBottomReversal>();

                //Bitmart Tables
                Db.CreateTable<BitmartAuth>();

                //CEXIO Tables
                Db.CreateTable<CEXIOAuth>();

                //CoinbasePro Tables
                Db.CreateTable<CoinbaseProAuth>();
                Db.CreateTable<Product>();

                //Coinbase Tables
                Db.CreateTable<CoinbaseAuth>();

                return Db;
            }
        }
    }
}