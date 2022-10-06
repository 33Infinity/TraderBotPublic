using Trader.Models;

namespace Trader.Utils {
    public static class CurrencyUtil {
        public static FromToCurrency ParseFromToCurrency(string aSymbol, string aCoinName) {
            if(!aCoinName.Contains(aSymbol)) return FromToCurrency.New(aSymbol, aCoinName);
            var fromCurrency = aCoinName.StartsWith(aSymbol) ? aSymbol : aCoinName.Substring(0, aCoinName.Length - aSymbol.Length);
            var toCurrency = aCoinName.StartsWith(aSymbol) ? aCoinName.Substring(aSymbol.Length, aCoinName.Length - aSymbol.Length) : aSymbol;
            return FromToCurrency.New(fromCurrency, toCurrency);
        }
    }
}