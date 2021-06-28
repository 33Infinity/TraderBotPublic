using Newtonsoft.Json;

namespace Trader.Utils {
    public static class ObjectUtil {
        public static string ToJsonString(this object anObj) => JsonConvert.SerializeObject(anObj, new JsonSerializerSettings
        {
            NullValueHandling = NullValueHandling.Ignore
        });
    }
}