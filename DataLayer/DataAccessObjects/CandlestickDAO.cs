namespace DataAccessObjects {
    public class CandlestickDAO : DataAccessObject<CandlestickDAO> {
        public override void Delete() {
            throw new NotImplementedException();
        }

        public override DataTransfterObjects.DataTransferObject Select() {
            return new DataTransfterObjects.CandlestickTO();
        }

        public override void Update() {
            throw new NotImplementedException();
        }
    }
}
