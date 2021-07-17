namespace Trader.Models {
    public class Coin : Model {
        public string Exchange { get; set; }
        public string Name { get; set; }
        public string DisplayName { get; set; }
        public bool Tradable { get; set; }
        public decimal Price { get; set; }
        public decimal Bid { get; set; }
        public decimal Ask { get; set; }
    }
}