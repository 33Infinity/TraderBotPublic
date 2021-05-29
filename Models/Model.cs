using SQLite;

namespace Trader.Models {
    public class Model {
        [PrimaryKey]
        [AutoIncrement]
        [Column("row_id")]
        public int row_id { get; set; }
    }
}