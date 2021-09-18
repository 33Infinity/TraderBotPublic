namespace Trader.Models {
    public class Triangle : Model {
        public string Exchange { get; set; }
        public string Symbol { get; set; }
        public string FirstPair { get; set; }
        public string SecondPair { get; set; }
        public string ThirdPair { get; set; }
    }
}