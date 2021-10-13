using System;
using System.ComponentModel.DataAnnotations;
using SQLite;

namespace Trader.Models {
    public class Model {
        [PrimaryKey]
        [AutoIncrement]
        [Column("row_id")]
        public int row_id { get; set; }
        [Timestamp]
        public DateTime datetime_insert { get; set; } = DateTime.Now;

        public string datetime_display { get; set; } = DateTime.Now.ToString();

        public object Shallowcopy() => MemberwiseClone();
    }
}