using System;

namespace Trader.Models {
    public class Action : Model {
        public Guid WorkflowId { get; set; }
        public string Type { get; set; }
        public string Status { get; set; }
        public string Strategy { get; set; }
    }
}