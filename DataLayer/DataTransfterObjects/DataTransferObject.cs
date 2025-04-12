namespace DataTransfterObjects {
    public abstract class DataTransferObject {
        public int? RowId { get; set; }
        public DateTime? DateTimeInsert { get; set; }
        public abstract string TableName { get; }
        public abstract List<Parameter> Params { get; set; }

        public virtual void UpdateParams() { }
    }
}