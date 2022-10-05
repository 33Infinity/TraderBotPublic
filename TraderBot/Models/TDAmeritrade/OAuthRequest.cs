namespace Trader.Models.TDAmeritrade {
    public class OAuthRequest {
        public string grant_type { get; set; }
        public string refresh_token { get; set; }
        public string client_id { get; set; }
    }
}
