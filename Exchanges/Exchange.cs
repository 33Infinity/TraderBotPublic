using System.Collections.Generic;
using Trader.Models;

namespace Trader.Exchanges {
    public abstract class Exchange {
        public abstract List<Coin> GetCoins();
    }
}