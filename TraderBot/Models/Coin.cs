namespace Trader.Models {
    public class Coin : Model {
        public string Exchange { get; set; }
        public string Name { get; set; }
        public string DisplayName { get; set; }
        public bool Tradable { get; set; }
        public decimal Price { get; set; }
        public decimal Bid { get; set; }
        public decimal Ask { get; set; }

        public Coin() { }

        private Coin(string anExchange, string aName, string aDisplayName, bool isTradable, decimal aPrice, decimal aBid, decimal anAsk) {
            Exchange = anExchange;
            Name = aName;
            DisplayName = aDisplayName;
            Tradable = isTradable;
            Price = aPrice;
            Bid = aBid;
            Ask = anAsk;
        }

        public static Coin New(string anExchange, string aName, string aDisplayName, bool isTradable, decimal aPrice, decimal aBid, decimal anAsk)
            => new Coin(anExchange, aName, aDisplayName, isTradable, aPrice, aBid, anAsk);
    }
}