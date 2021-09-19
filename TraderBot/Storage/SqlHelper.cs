using System.Collections.Generic;
using System.Text;
using static Trader.Storage.LocalStorage;

namespace Trader.Storage {
    public class SqlHelper {
        public static void Insert<T>(T aModel) => Database.Insert(aModel);

        public static void Update<T>(T aModel) => Database.Update(aModel);

        public static void Delete<T>(T aModel) => Database.Delete(aModel);

        public static void DeleteAll<T>() => Database.DeleteAll<T>();

        public static List<T> FindWhere<T>(string[] someColumns, Clause[] someClauses) where T : class, new() {
            var sb = new StringBuilder();
            sb.Append("select ");
            sb.Append(BuildColums(someColumns));
            sb.Append($" from {typeof(T).Name}");
            sb.Append(BuildClauses(someClauses));
            return Database.Query<T>(sb.ToString());
        }

        public static int Count<T>() where T : class, new() => Database.Query<T>($"select * from {typeof(T).Name}").Count;

        public static List<T> Select<T>() where T : class, new() => Database.Query<T>($"select * from {typeof(T).Name}");
        public static List<T> SelectTopX<T>(int aTopX) where T : class, new() => Database.Query<T>($"select * from {typeof(T).Name} order by row_id desc LIMIT {aTopX}");

        private static string BuildColums(string[] someColumns) => string.Join(",", someColumns);

        private static string BuildClauses(Clause[] someClauses) {
            if (someClauses == null || someClauses.Length == 0) return "";
            var sb = new StringBuilder();
            sb.Append(" where ");
            foreach (var clause in someClauses) sb.Append(clause);
            return sb.ToString();
        }
    }
}