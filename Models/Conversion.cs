namespace Trader.Models {
    public class Conversion : Model {
        public string ConversionId { get; set; }
        public string FromCurrencyType { get; set; }
        public string ToCurrencyType { get; set; }
        public decimal Amount { get; set; }
    }
}