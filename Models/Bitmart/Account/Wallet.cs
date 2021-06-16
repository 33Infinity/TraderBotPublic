using System;
using System.Collections.Generic;
using System.Text;

namespace Trader.Models.Bitmart.Account
{
    public class Wallet
    {
        public string currency { get; set; }
        public string name { get; set; }
        public string available { get; set; }
        public string frozen { get; set; }
    }
}
