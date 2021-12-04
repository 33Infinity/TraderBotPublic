using System.Threading;

namespace Utilities {
    public static class ThreadingUtil {
        public static void WaitXSeconds(int aNumberOfSeconds) => Thread.Sleep(aNumberOfSeconds * 1000);
        public static void WaitXMinutes(int aNumberOfMinutes) => Thread.Sleep(aNumberOfMinutes * 1000 * 60);
    }
}