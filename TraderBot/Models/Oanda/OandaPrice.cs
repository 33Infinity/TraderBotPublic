using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Trader.Models.Oanda
{
    public class OandaPrice
    {
        public string Instrument { get; init; }
        public double Bid { get; init; }
        public double RawBid { get; init; }
        public double Ask { get; init; }
        public double RawAsk { get; init; }
        public DateTime Time { get; init; }          // local, matches your candle convention
        public double Mid => (Bid + Ask) / 2.0;
    }
}
