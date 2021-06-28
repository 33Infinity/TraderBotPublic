using System;

namespace Trader.Models {
    public class Conversion : Model {
        public long ConversionId { get; set; }
        public string FromCurrencyType { get; set; }
        public string ToCurrencyType { get; set; }
        public decimal Amount { get; set; }
        public Guid ActionId { get; set; }
    }
}