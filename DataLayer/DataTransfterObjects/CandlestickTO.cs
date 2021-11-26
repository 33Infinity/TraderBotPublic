namespace DataTransfterObjects {
    public class CandlestickTO : DataTransferObject {
        private const string TABLENAME = "Candlestick";
        public string Exchange { get; set; }
        public string Symbol { get; set; }
        public DateTime DateTimeOpen { get; set; }
        public DateTime DateTimeClose { get; set; }
        public double Opening { get; set; }
        public double Closing { get; set; }
        public double Low { get; set; }
        public double High { get; set; }
        public double Volume { get; set; }
        public override List<Parameter> Params { get; set; }
        public override string TableName => TABLENAME; 

        public CandlestickTO() { }
        public static CandlestickTO New(string anExchange,  string aSymbol, DateTime anOpenTime, DateTime aCloseTime, double anOpen, double aClose, double aLow, double aHigh, double aVolume) 
            => new CandlestickTO(anExchange, aSymbol, anOpenTime, aCloseTime, anOpen, aClose, aHigh, aLow, aVolume);
        private CandlestickTO(string anExchange, string aSymbol, DateTime anOpenTime, DateTime aCloseTime, double anOpen, double aClose, double aLow, double aHigh, double aVolume) {
            Exchange = anExchange;
            Symbol = aSymbol;
            DateTimeOpen = anOpenTime;
            DateTimeClose = aCloseTime;
            Opening = anOpen;
            Closing = aClose;
            Low = aLow;
            High = aHigh;
            Volume = aVolume;
            Params = new List<Parameter>();
            Params.Add(Parameter.New(nameof(Exchange), Exchange));
            Params.Add(Parameter.New(nameof(Symbol), Symbol));
            Params.Add(Parameter.New(nameof(DateTimeOpen), DateTimeOpen));
            Params.Add(Parameter.New(nameof(DateTimeClose), DateTimeClose));
            Params.Add(Parameter.New(nameof(Opening), Opening));
            Params.Add(Parameter.New(nameof(Closing), Closing));
            Params.Add(Parameter.New(nameof(Low), Low));
            Params.Add(Parameter.New(nameof(High), High));
            Params.Add(Parameter.New(nameof(Volume), Volume));
        }
    }
}
