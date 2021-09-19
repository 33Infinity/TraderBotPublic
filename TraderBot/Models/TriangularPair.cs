namespace Trader.Models {
    public class TriangularPair {
        public Coin Coin1 { get; }
        public Coin Coin2 { get; }
        public Coin Coin3 { get; }

        public TriangularPair() { }

        private TriangularPair(Coin aCoin1, Coin aCoin2, Coin aCoin3) {
            Coin1 = aCoin1;
            Coin2 = aCoin2;
            Coin3 = aCoin3;
        }

        public static TriangularPair New(Coin aCoin1, Coin aCoin2, Coin aCoin3) => new TriangularPair(aCoin1, aCoin2, aCoin3);
    }
}