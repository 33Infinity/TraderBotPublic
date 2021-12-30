using DataAccessObjects;

namespace BusinessObjects {
    public class TradingPairBO : BusinessObject<TradingPairBO> {
        public string Exchange { get; set; }
        public string Symbol { get; set; }
        public int Precision { get; set; }
        public override void Delete() {
            throw new NotImplementedException();
        }

        public override void Save() {
            throw new NotImplementedException();
        }

        public override void Update() {
            throw new NotImplementedException();
        }

        public static List<TradingPairBO> Get() {
            var tradingPairBOs = new List<TradingPairBO>();
            var tradingPairDAO = new TradingPairDAO();
            var tradingPairTOs = tradingPairDAO.Get();
            foreach (var tradingPairTO in tradingPairTOs) {
                tradingPairBOs.Add(new TradingPairBO(tradingPairTO.Exchange, tradingPairTO.Symbol));
            }
            return tradingPairBOs;
        }

        public static List<TradingPairBO> GetByExchange(string anExchange) {
            var tradingPairBOs = new List<TradingPairBO>();
            var tradingPairDAO = new TradingPairDAO();
            var tradingPairTOs = tradingPairDAO.GetByExchange(anExchange);
            foreach (var tradingPairTO in tradingPairTOs) {
                tradingPairBOs.Add(new TradingPairBO(anExchange, tradingPairTO.Symbol));
            }
            return tradingPairBOs;
        }

        private TradingPairBO(string anExchange, string aSymbol) {
            Exchange = anExchange;
            Symbol = aSymbol;
        }
    }
}
