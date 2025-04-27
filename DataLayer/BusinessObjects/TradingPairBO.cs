using System.Security.Cryptography;
using System.Threading.Tasks;
using DataAccessObjects;
using DataTransfterObjects;

namespace BusinessObjects {
    public class TradingPairBO : BusinessObject<TradingPairBO> {
        public string Exchange { get; set; }
        public string Symbol { get; set; }
        public decimal LastTradePrice { get; set; }
        public int Precision { get; set; }
        public override void Delete() {
            throw new NotImplementedException();
        }

        public override void Save() {
            var tradingPairDAO = new TradingPairDAO();
            var tradeTO = TradingPairTO.New(null, Exchange, Symbol, LastTradePrice);
            tradingPairDAO.Insert(tradeTO);
        }
        public override void Update() {
            throw new NotImplementedException();
        }

        public static List<TradingPairBO> Get() {
            var tradingPairBOs = new List<TradingPairBO>();
            var tradingPairDAO = new TradingPairDAO();
            var tradingPairTOs = tradingPairDAO.Get();
            foreach (var tradingPairTO in tradingPairTOs) {
                tradingPairBOs.Add(new TradingPairBO(tradingPairTO.Exchange, tradingPairTO.Symbol, tradingPairTO.LastTradePrice));
            }
            return tradingPairBOs;
        }

        public static List<TradingPairBO> GetByExchange(string anExchange) {
            var tradingPairBOs = new List<TradingPairBO>();
            var tradingPairDAO = new TradingPairDAO();
            var tradingPairTOs = tradingPairDAO.GetByExchange(anExchange);
            foreach (var tradingPairTO in tradingPairTOs) {
                tradingPairBOs.Add(new TradingPairBO(anExchange, tradingPairTO.Symbol, tradingPairTO.LastTradePrice));
            }
            return tradingPairBOs;
        }

        public static TradingPairBO New(string anExchange, string aSymbol, decimal aLastTradePrice) => new TradingPairBO(anExchange, aSymbol, aLastTradePrice);

        private TradingPairBO(string anExchange, string aSymbol, decimal aLastTradePrice) {
            Exchange = anExchange;
            Symbol = aSymbol;
            LastTradePrice = aLastTradePrice;
        }
    }
}
