using System.Collections.Generic;
using Trader.Models;

namespace Trader.Exchanges {
    public abstract class Exchange<T> {
        public abstract List<Coin> GetCoins();
    }
}