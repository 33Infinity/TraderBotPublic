using System.Threading;

namespace Trader.Utils {
    public static class ThreadingUtil {
        public static void WaitXSeconds(int aNumberOfSeconds) => Thread.Sleep(aNumberOfSeconds * 1000);
    }
}