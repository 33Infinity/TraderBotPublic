using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using log4net.DateFormatter;

namespace Trader.Models {
    public class Stock {
        public DateTime Time { get; set; }
        public string Symbol { get; set; }
        public decimal OpenPrice { get; set; }
        public decimal ClosePrice { get; set; }
        public decimal High { get; set; }
        public decimal Low { get; set; }
        public decimal Bid { get; set; }
        public decimal Ask { get; set; }
        public decimal Volume { get; set; }

        public static Stock New(DateTime aTime, string aSymbol, decimal anOpenPrice, decimal aClosePrice, decimal aHigh, decimal aLow, decimal aBid, decimal anAsk, decimal aVolume)
            => new Stock(aTime, aSymbol, anOpenPrice, aClosePrice, aHigh, aLow, aBid, anAsk, aVolume);
        private Stock(DateTime aTime, string aSymbol, decimal anOpenPrice, decimal aClosePrice, decimal aHigh, decimal aLow, decimal aBid, decimal anAsk, decimal aVolume) {
            Symbol = aSymbol;
            OpenPrice = anOpenPrice;
            ClosePrice = aClosePrice;
            High = aHigh;
            Low = aLow;
            Time = aTime;
            Bid = aBid;
            Ask = anAsk;
            Volume = aVolume;
        }


    }
}
