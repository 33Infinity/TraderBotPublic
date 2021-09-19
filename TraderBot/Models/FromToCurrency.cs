namespace Trader.Models {
    public class FromToCurrency {
        public string FromCurrency { get; set; }
        public string ToCurrency { get; set; }

        private FromToCurrency(string aFromCurrency, string aToCurrency) {
            FromCurrency = aFromCurrency;
            ToCurrency = aToCurrency;
        }

        public static FromToCurrency New(string aFromCurrency, string aToCurrency) => new FromToCurrency(aFromCurrency, aToCurrency);
    }
}