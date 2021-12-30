namespace Web.Models {
    public class Symbol {
        public string Exchange {  get; set; }
        public string Name {  get; set; }
        public int Precision {  get; set; }
        private Symbol(string anExchange, string aName, int aPrecision) {
            Exchange = anExchange;
            Name = aName;
            Precision = aPrecision;
        }
        public static Symbol New(string anExchange, string aName, int aPrecision) => new Symbol(anExchange, aName, aPrecision); 
        
    }
}
