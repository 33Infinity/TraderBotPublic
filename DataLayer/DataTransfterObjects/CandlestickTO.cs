using Utilities;

namespace DataTransfterObjects {
    public class CandlestickTO : DataTransferObject {
        public const string TABLENAME = "Candlestick";
        public string Exchange { get; set; }
        public string Symbol { get; set; }
        public DateTime DateTimeOpen { get; set; }
        public DateTime DateTimeClose { get; set; }
        public double Opening { get; set; }
        public double Closing { get; set; }
        public double Low { get; set; }
        public double High { get; set; }
        public double Volume { get; set; }
        public double Bid { get; set; }
        public double Ask { get; set; }
        public double NumberOfTrades { get; set; }
        public double TakerBuyBaseAssetVolume { get; set; }
        public override List<Parameter> Params { get; set; }
        public override string TableName => TABLENAME; 

        public static CandlestickTO New(string anExchange,  string aSymbol, DateTime anOpenTime, DateTime aCloseTime, double anOpen, double aClose,
            double aLow, double aHigh, double aVolume, double aBid, double anAsk, double aNumberOfTrades, double aTakerBuyBaseAssetVolume) 
            => new CandlestickTO(null, null, anExchange, aSymbol, anOpenTime, aCloseTime, anOpen, aClose, aLow, aHigh, aVolume, aBid, anAsk, aNumberOfTrades, aTakerBuyBaseAssetVolume);
        public static CandlestickTO New(List<KeyValuePair<string, string>> someKeyValuePairs) {
            var rowId = someKeyValuePairs.Find(eachPair => eachPair.Key == nameof(DataTransferObject.RowId)).Value.ToInteger();
            var dateTimeInsert = someKeyValuePairs.Find(eachPair => eachPair.Key == nameof(DataTransferObject.DateTimeInsert)).Value.ToDatetime();
            var exchange = someKeyValuePairs.Find(eachPair => eachPair.Key == nameof(Exchange)).Value;
            var symbol = someKeyValuePairs.Find(eachPair => eachPair.Key == nameof(Symbol)).Value;
            var dateTimeOpen = someKeyValuePairs.Find(eachPair => eachPair.Key == nameof(DateTimeOpen)).Value;
            var dateTimeClose = someKeyValuePairs.Find(eachPair => eachPair.Key == nameof(DateTimeClose)).Value;
            var opening = someKeyValuePairs.Find(eachPair => eachPair.Key == nameof(Opening)).Value;
            var closing = someKeyValuePairs.Find(eachPair => eachPair.Key == nameof(Closing)).Value;
            var low = someKeyValuePairs.Find(eachPair => eachPair.Key == nameof(Low)).Value;
            var high = someKeyValuePairs.Find(eachPair => eachPair.Key == nameof(High)).Value;
            var volume = someKeyValuePairs.Find(eachPair => eachPair.Key == nameof(Volume)).Value;
            var bid = someKeyValuePairs.Find(eachPair => eachPair.Key == nameof(Bid)).Value;
            var ask = someKeyValuePairs.Find(eachPair => eachPair.Key == nameof(Ask)).Value;
            var numberOfTrades = someKeyValuePairs.Find(eachPair => eachPair.Key == nameof(NumberOfTrades)).Value;
            var takerBuyBaseAssetVolumne = someKeyValuePairs.Find(eachPair => eachPair.Key == nameof(TakerBuyBaseAssetVolume)).Value;
            return new CandlestickTO(rowId, dateTimeInsert, exchange, symbol, dateTimeOpen.ToDatetime(), dateTimeClose.ToDatetime(),
                opening.ToDouble(), closing.ToDouble(), low.ToDouble(), high.ToDouble(), volume.ToDouble(), bid.ToDouble(), ask.ToDouble(), numberOfTrades.ToDouble(), takerBuyBaseAssetVolumne.ToDouble());    
        }
        private CandlestickTO(int? aRowId, DateTime? aDateTimeInsert, string anExchange, string aSymbol, DateTime anOpenTime, DateTime aCloseTime,
            double anOpen, double aClose, double aLow, double aHigh, double aVolume, double aBid, double anAsk, double aNumberOfTrades, double aTakerBuyBaseAssetVolume) {
            Exchange = anExchange;
            Symbol = aSymbol;
            DateTimeOpen = anOpenTime;
            DateTimeClose = aCloseTime;
            Opening = anOpen;
            Closing = aClose;
            Low = aLow;
            High = aHigh;
            Volume = aVolume;
            Bid = aBid;
            Ask = anAsk;
            NumberOfTrades = aNumberOfTrades;
            TakerBuyBaseAssetVolume = aTakerBuyBaseAssetVolume;
            RowId = aRowId;
            DateTimeInsert = aDateTimeInsert;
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
            Params.Add(Parameter.New(nameof(Bid), Bid));
            Params.Add(Parameter.New(nameof(Ask), Ask));
            Params.Add(Parameter.New(nameof(NumberOfTrades), NumberOfTrades));
            Params.Add(Parameter.New(nameof(TakerBuyBaseAssetVolume), TakerBuyBaseAssetVolume));
        }

        public override void UpdateParams() {
            Params = new List<Parameter>
            {
                Parameter.New(nameof(Exchange), Exchange),
                Parameter.New(nameof(Symbol), Symbol),
                Parameter.New(nameof(DateTimeOpen), DateTimeOpen),
                Parameter.New(nameof(DateTimeClose), DateTimeClose),
                Parameter.New(nameof(Opening), Opening),
                Parameter.New(nameof(Closing), Closing),
                Parameter.New(nameof(Low), Low),
                Parameter.New(nameof(High), High),
                Parameter.New(nameof(Volume), Volume),
                Parameter.New(nameof(Bid), Bid),
                Parameter.New(nameof(Ask), Ask),
                Parameter.New(nameof(NumberOfTrades), NumberOfTrades),
                Parameter.New(nameof(TakerBuyBaseAssetVolume), TakerBuyBaseAssetVolume)
            };
        }

        public CandlestickTO() { }

    }
}
