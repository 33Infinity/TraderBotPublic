namespace Trader.Models {
    public class Action : Model {
        public string ActionId { get; set; }
        public string Type { get; set; }
        public string RefId { get; set; }
        public string Status { get; set; }
    }
}