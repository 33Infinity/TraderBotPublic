namespace Trader.Models.OpenAi {
    public sealed class FeatureSnapshot {
        [Newtonsoft.Json.JsonProperty("body_ratio")]
        public double BodyRatio { get; set; }

        [Newtonsoft.Json.JsonProperty("vol_z50")]
        public double VolZ50 { get; set; }
    }

}
