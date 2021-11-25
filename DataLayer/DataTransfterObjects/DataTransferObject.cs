namespace DataTransfterObjects {
    public abstract class DataTransferObject {
        public abstract string TableName { get; }
        public abstract List<Parameter> Params { get; set; }
    }
}