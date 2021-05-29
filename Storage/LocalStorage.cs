using System;
using System.IO;
using Trader.Models;
using SQLite;
using Trader.Models.CoinbasePro;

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

                //CoinbasePro Tables
                Db.CreateTable<CoinbaseProAuth>();
                Db.CreateTable<Product>();
                
                return Db;
            }
        }
    }
}