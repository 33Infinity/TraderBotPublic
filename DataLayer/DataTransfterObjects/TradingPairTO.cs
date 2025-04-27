using System.ComponentModel;
using System.Security.Cryptography;
using System.Threading.Tasks;

namespace DataTransfterObjects {
    public class TradingPairTO : DataTransferObject {
        public static string TABLENAME = "TradingPair";
        public string Exchange { get; set; }
        public string Symbol { get; set; }
        public decimal LastTradePrice { get; set; }

        public override List<Parameter> Params { get; set; }
        public override string TableName => TABLENAME;

        public override void UpdateParams() {
            Params = new List<Parameter>
            {
                Parameter.New(nameof(Exchange), Exchange),
                Parameter.New(nameof(Symbol), Symbol),
                Parameter.New(nameof(LastTradePrice), LastTradePrice),
            };
        }

        public static TradingPairTO New(int? aRowId, string anExchange, string aSymbol, decimal aTradePrice) => new TradingPairTO(aRowId, anExchange, aSymbol, aTradePrice);
        private TradingPairTO(int? aRowId, string anExchange, string aSymbol, decimal aTradePrice) {
            RowId = aRowId;
            Exchange = anExchange;
            Symbol = aSymbol;
            LastTradePrice = aTradePrice;
            Params = new List<Parameter>();
            Params.Add(Parameter.New(nameof(Exchange), Exchange));
            Params.Add(Parameter.New(nameof(Symbol), Symbol));
            Params.Add(Parameter.New(nameof(LastTradePrice), LastTradePrice));
        }
    }
}
