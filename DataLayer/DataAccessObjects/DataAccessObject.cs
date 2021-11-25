using System.Data;
using System.Data.SqlClient;
using DataTransfterObjects;
using Utilities;

namespace DataAccessObjects {
    public abstract class DataAccessObject<T> {
        private const string _connectionString = "Data Source=localhost\\SQLEXPRESS;Initial Catalog=Trader;Integrated Security=true";
                
        public virtual void Insert(DataTransferObject aTransferObject) {
            var columnNames = "";
            var columnValues = "";
            foreach (var param in aTransferObject.Params) {
                columnNames += $"{param.Name},";
                columnValues += $"@{param.Name},";
            }
            var sql = $"INSERT INTO {aTransferObject.TableName}({columnNames.RemoveLastX(1)})VALUES({columnValues.RemoveLastX(1)})";
            DoTransaction(sql, aTransferObject.Params);
        }
        public abstract DataTransferObject Select();
        public abstract void Delete();
        public abstract void Update();
        protected void DoTransaction(string aSqlStatement, List<Parameter> someParameters) {
            using (SqlConnection connection = new SqlConnection(_connectionString)) {
                connection.Open();
                using (SqlCommand cmd = new SqlCommand(aSqlStatement, connection)) {
                    foreach(var parameter in someParameters) {
                        cmd.Parameters.AddWithValue($"@{parameter.Name}", parameter.Value);
                    }
                    cmd.CommandType = CommandType.Text;
                    cmd.ExecuteNonQuery();
                }
            }
        }
    }
}