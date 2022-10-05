using System.Reflection.Metadata;
using System.Security.Cryptography;
using System.Threading.Tasks;
using DataAccessObjects;
using DataTransfterObjects;
using Utilities;

namespace BusinessObjects {
    public class AuthBO : BusinessObject<AuthBO> {
        public string Exchange { get; set; }
        public string Username { get; set; }
        public string ApiKey { get; set; }
        public string ApiSecret { get; set; }
        public string Memo { get; set; }
        public string Symbol { get; set; }
        public string AccessToken { get; set; }
        public string RefreshToken { get; set; }


        public static AuthBO? GetByExchangeUsername(string anExchange, string aUsername) {
            var authDAO = new AuthDAO();
            var authTO = authDAO.GetByExchangeUsername(anExchange, aUsername);
            if(authTO == null) return null;
            var decryptedApiKey = authTO.ApiKey;
            var decryptedApiSecret = authTO.ApiSecret;
            return authTO != null ? new AuthBO(anExchange, aUsername, decryptedApiKey, decryptedApiSecret, authTO.ApiSecret, authTO.Symbol, authTO.AccessToken, authTO.RefreshToken) : null;
        }

        public static AuthBO New(string anExchange, string aUsername, string anApiKey, string anApiSecret, string aMemo, string aSymbol, string anAccessToken, string aRefreshToken) {
            var decryptedApiKey = anApiKey;
            var decryptedApiSecret = anApiSecret;
            return new AuthBO(anExchange, aUsername, decryptedApiKey, decryptedApiSecret, aMemo, aSymbol, anAccessToken, aRefreshToken);
        }

        private AuthBO(string anExchange, string aUsername, string anApiKey, string anApiSecret, string aMemo, string aSymbol, string anAccessToken, string aRefreshToken) {
            Exchange = anExchange;
            Username = aUsername;
            ApiKey = anApiKey;
            ApiSecret = anApiSecret;
            Memo = aMemo;
            Symbol = aSymbol;
            AccessToken = anAccessToken;
            RefreshToken = aRefreshToken;
        }

        public override void Delete() {
            throw new NotImplementedException();
        }

        public override void Save() {
            var encryptedApiKey = ApiKey;
            var encryptedApiSecret = ApiSecret;
            var authTo = AuthTO.New(null, null, Exchange, Username, encryptedApiKey, encryptedApiSecret, Memo, Symbol, AccessToken, RefreshToken);
            var authDAO = new AuthDAO();
            authDAO.Insert(authTo);
        }

        public void UpdateAccessToken(string aNewToken) {
            var authDAO = new AuthDAO();
            var authTO = authDAO.GetByExchangeUsername(Exchange, Username);
            AccessToken = aNewToken;
            if (authTO != null) {
                var anAuthTOtoUpdate = AuthTO.New(authTO.RowId, authTO.DateTimeInsert, Exchange, Username, ApiKey, ApiSecret, Memo, Symbol, aNewToken, RefreshToken);
                authDAO.Update(anAuthTOtoUpdate);
            }
        }

        public override void Update() {
            throw new NotImplementedException();
        }
    }
}
