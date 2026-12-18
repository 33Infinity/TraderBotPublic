using System.Collections.Concurrent;
using System.Data;
using System.Globalization;
using DataTransfterObjects;
using Microsoft.Data.Sqlite;
using Utilities;

namespace DataAccessObjects {
    public abstract class DataAccessObject {
        /// <summary>Format of every date/time stored in, or compared against, the database.</summary>
        public const string DB_DATETIME_FORMAT = "yyyy-MM-dd HH:mm:ss";

        /// <summary>Environment variable that overrides the database location.</summary>
        public const string DB_PATH_VARIABLE = "TRADER_DB_PATH";

        private const string SCHEMA_RESOURCE = "schema.sql";
        private static readonly ConcurrentDictionary<string, bool> _initializedDatabases = new();

        /// <summary>
        /// The SQLite database file: $TRADER_DB_PATH when set, otherwise trader.db in the
        /// repository's db/ folder (found by walking up from the working and app directories).
        /// </summary>
        public static string DatabasePath {
            get {
                var configured = Environment.GetEnvironmentVariable(DB_PATH_VARIABLE);
                if (!string.IsNullOrWhiteSpace(configured)) return Path.GetFullPath(configured);
                return Path.Combine(FindDbDirectory() ?? Directory.GetCurrentDirectory(), "trader.db");
            }
        }

        public virtual void Insert(DataTransferObject aTransferObject) {
            var columnNames = "";
            var columnValues = "";
            foreach (var param in aTransferObject.Params) {
                if (param.Value != null) {
                    columnNames += $"{param.Name},";
                    columnValues += $"@{param.Name},";
                }
            }
            var sql = $"INSERT INTO {aTransferObject.TableName}({columnNames.RemoveLastX(1)})VALUES({columnValues.RemoveLastX(1)})";
            DoTransaction(sql, aTransferObject.Params);
        }
        public virtual List<QueryResult> Select(string aSqlStatement, List<Parameter> someParameters) => DoTransactionWithGet(aSqlStatement, someParameters);
        public virtual void Delete(DataTransferObject aTransferObject) {
            var sql = $"DELETE FROM {aTransferObject.TableName} WHERE {nameof(aTransferObject.RowId)}={aTransferObject.RowId}";
            DoTransaction(sql, new List<Parameter>());
        }
        public virtual void Update(DataTransferObject aTransferObject) {
            aTransferObject.UpdateParams();
            var valuesToUpdate = " SET ";
            foreach (var param in aTransferObject.Params) {
                if (param.Value == null) continue;
                valuesToUpdate += $"{param.Name}=@{param.Name},";
            }
            valuesToUpdate = valuesToUpdate.RemoveLastX(1) + " WHERE ";
            var sql = $"UPDATE {aTransferObject.TableName} {valuesToUpdate} {nameof(aTransferObject.RowId)}={aTransferObject.RowId}";
            DoTransaction(sql, aTransferObject.Params);
        }

        /// <summary>Formats a date/time the way the database stores it.</summary>
        protected static string ToDbDateTime(DateTime aDateTime) => aDateTime.ToString(DB_DATETIME_FORMAT, CultureInfo.InvariantCulture);

        /// <summary>
        /// Normalizes a caller-supplied date/time string (culture or ISO-8601 format) to the stored
        /// format, so text comparisons in SQL order correctly. Unparseable input is passed through.
        /// </summary>
        protected static string ToDbDateTime(string aDateTime) {
            const DateTimeStyles styles = DateTimeStyles.RoundtripKind | DateTimeStyles.AllowWhiteSpaces;
            if (DateTime.TryParse(aDateTime, CultureInfo.CurrentCulture, styles, out var parsed) ||
                DateTime.TryParse(aDateTime, CultureInfo.InvariantCulture, styles, out parsed)) {
                return ToDbDateTime(parsed);
            }
            return aDateTime;
        }

        private static object ToDbValue(object? aValue) => aValue switch {
            null => DBNull.Value,
            DateTime dateTime => ToDbDateTime(dateTime),
            _ => aValue
        };

        private static string? FindDbDirectory() {
            foreach (var start in new[] { Directory.GetCurrentDirectory(), AppContext.BaseDirectory }) {
                for (var dir = new DirectoryInfo(start); dir != null; dir = dir.Parent) {
                    var candidate = Path.Combine(dir.FullName, "db");
                    if (File.Exists(Path.Combine(candidate, SCHEMA_RESOURCE))) return candidate;
                }
            }
            return null;
        }

        private static SqliteConnection OpenConnection() {
            var path = DatabasePath;
            var connection = new SqliteConnection(new SqliteConnectionStringBuilder { DataSource = path }.ToString());
            connection.Open();
            if (!_initializedDatabases.ContainsKey(path)) {
                ApplySchema(connection);
                _initializedDatabases[path] = true;
            }
            return connection;
        }

        private static void ApplySchema(SqliteConnection aConnection) {
            using var stream = typeof(DataAccessObject).Assembly.GetManifestResourceStream(SCHEMA_RESOURCE)
                ?? throw new InvalidOperationException($"Embedded resource '{SCHEMA_RESOURCE}' is missing.");
            using var reader = new StreamReader(stream);
            using var cmd = aConnection.CreateCommand();
            cmd.CommandText = reader.ReadToEnd();
            cmd.ExecuteNonQuery();
        }

        private static void AddParameters(SqliteCommand aCommand, List<Parameter> someParameters, bool skipNulls) {
            foreach (var parameter in someParameters) {
                if (skipNulls && parameter.Value == null) continue;
                aCommand.Parameters.AddWithValue($"@{parameter.Name}", ToDbValue(parameter.Value));
            }
        }

        private void LogSqlWithParameters(SqliteCommand command) {
            var sql = command.CommandText;
            foreach (SqliteParameter param in command.Parameters) {
                sql = sql.Replace(param.ParameterName, FormatSqlValue(param.Value));
            }
            Console.WriteLine("Executing SQL:");
            Console.WriteLine(sql);
        }

        private string FormatSqlValue(object? value) {
            if (value == null || value == DBNull.Value)
                return "NULL";

            if (value is string || value is DateTime)
                return $"'{value.ToString()!.Replace("'", "''")}'";

            if (value is bool b)
                return b ? "1" : "0";

            return value.ToString() ?? "NULL";
        }

        protected void DoTransaction(string aSqlStatement, List<Parameter> someParameters) {
            try {
                using var connection = OpenConnection();
                using var cmd = new SqliteCommand(aSqlStatement, connection);
                AddParameters(cmd, someParameters, skipNulls: true);
                cmd.CommandType = CommandType.Text;
                //LogSqlWithParameters(cmd);
                cmd.ExecuteNonQuery();
            } catch (Exception ex) {
                //Console.WriteLine(ex.ToString());
            }
        }

        protected List<QueryResult> DoTransactionWithGet(string aSqlStatement, List<Parameter> someParameters) {
            var queryResults = new List<QueryResult>();
            using var connection = OpenConnection();
            using var cmd = new SqliteCommand(aSqlStatement, connection);
            AddParameters(cmd, someParameters, skipNulls: false);
            cmd.CommandType = CommandType.Text;
            using var reader = cmd.ExecuteReader();
            while (reader.Read()) {
                var kvps = new List<KeyValuePair<string, string>>();
                for (int i = 0; i < reader.FieldCount; i++) {
                    var columnName = reader.GetName(i).Trim();
                    var columnValue = reader[columnName].ToString()!.Trim();
                    kvps.Add(new KeyValuePair<string, string>(columnName, columnValue));
                }
                queryResults.Add(QueryResult.New(kvps));
            }
            return queryResults;
        }
    }
}
