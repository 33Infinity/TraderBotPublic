using System.Data;
using System.Data.SqlClient;
using DataTransfterObjects;
using Utilities;

namespace DataAccessObjects {
    public abstract class DataAccessObject {
        private const string _connectionString = "Data Source=localhost\\SQLEXPRESS;Initial Catalog=Trader;Integrated Security=true";
                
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

        private void LogSqlWithParameters(SqlCommand command) {
            var sql = command.CommandText;
            foreach (SqlParameter param in command.Parameters) {
                var value = param.Value is DBNull ? "NULL" : param.Value.ToString();
                sql = sql.Replace(param.ParameterName, FormatSqlValue(param.Value));
            }
            Console.WriteLine("Executing SQL:");
            Console.WriteLine(sql);
        }

        private string FormatSqlValue(object value) {
            if (value == null || value == DBNull.Value)
                return "NULL";

            if (value is string || value is DateTime)
                return $"'{value.ToString().Replace("'", "''")}'";

            if (value is bool b)
                return b ? "1" : "0";

            return value.ToString();
        }

        protected void DoTransaction(string aSqlStatement, List<Parameter> someParameters) {
            try
            {
                using (SqlConnection connection = new SqlConnection(_connectionString))
                {
                    connection.Open();
                    using (SqlCommand cmd = new SqlCommand(aSqlStatement, connection))
                    {
                        foreach (var parameter in someParameters)
                        {
                            if (parameter.Value != null)
                            {
                                cmd.Parameters.AddWithValue($"@{parameter.Name}", parameter.Value);
                            }
                        }
                        cmd.CommandType = CommandType.Text;
                        //LogSqlWithParameters(cmd);
                        cmd.ExecuteNonQuery();
                    }
                }
            } catch(Exception ex) { 
                //Console.WriteLine(ex.ToString());
            }
        }

        protected List<QueryResult> DoTransactionWithGet(string aSqlStatement, List<Parameter> someParameters) {
            var queryResults = new List<QueryResult>();
            using (SqlConnection connection = new SqlConnection(_connectionString)) {
                connection.Open();
                using (SqlCommand cmd = new SqlCommand(aSqlStatement, connection)) {
                    foreach (var parameter in someParameters) {
                        cmd.Parameters.AddWithValue($"@{parameter.Name}", parameter.Value);
                    }
                    cmd.CommandType = CommandType.Text;
                    cmd.ExecuteNonQuery();
                    using (SqlDataReader reader = cmd.ExecuteReader()) {
                        while (reader.Read()) {
                            var kvps = new List<KeyValuePair<string, string>>();
                            for (int i = 0; i < reader.FieldCount; i++) {
                                var columnName = reader.GetName(i).Trim();
                                var columnValue = reader[columnName].ToString().Trim();
                                kvps.Add(new KeyValuePair<string, string>(columnName, columnValue));
                            }
                            queryResults.Add(QueryResult.New(kvps));
                        }
                    }
                }
            }
            return queryResults;
        }
    }
}