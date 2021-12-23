namespace DataTransfterObjects {
    public class AuthTO : DataTransferObject {
        public static string TABLENAME = "Auth";
        public string Exchange { get; set; }
        public string Username { get; set; }
        public string ApiKey { get; set; }
        public string ApiSecret { get; set; }
        public string Memo { get; set; }
        public string Symbol { get; set; }

        public override List<Parameter> Params { get; set; }
        public override string TableName => TABLENAME;

        public static AuthTO New(string anExchange, string aUsername, string anApiKey, string anApiSecret, string aMemo, string aSymbol)
            => new AuthTO(anExchange, aUsername, anApiKey, anApiSecret, aMemo, aSymbol);
        private AuthTO(string anExchange, string aUsername, string anApiKey, string anApiSecret, string aMemo, string aSymbol) {
            Exchange = anExchange;
            Username = aUsername;
            ApiKey = anApiKey;
            ApiSecret = anApiSecret;
            Memo = aMemo;
            Symbol = aSymbol;
            Params = new List<Parameter>();
            Params.Add(Parameter.New(nameof(Exchange), Exchange));
            Params.Add(Parameter.New(nameof(Username), Username));
            Params.Add(Parameter.New(nameof(ApiKey), ApiKey));
            Params.Add(Parameter.New(nameof(ApiSecret), ApiSecret));
            Params.Add(Parameter.New(nameof(Memo), Memo));
            Params.Add(Parameter.New(nameof(Symbol), Symbol));
        }
    }
}
