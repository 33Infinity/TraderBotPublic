namespace Trader.Models {
    public class Transfer : Model {
        public string FromExchange { get; set; }
        public string ToExchange { get; set; }
        public decimal StartingAmount { get; set; }
        public decimal EndingAmount { get; set; }
        public string CurrencyType { get; set; }
        public bool LowToHigh { get; set; }
        public bool ReverseTransfer { get; set; }
    }
}