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

        public static AuthBO? GetByExchangeUsername(string anExchange, string aUsername) {
            var authDAO = new AuthDAO();
            var authTO = authDAO.GetByExchangeUsername(anExchange, aUsername);
            if(authTO == null) return null;
            var decryptedApiKey = Crypto.DecryptStringAES(authTO.ApiKey);
            var decryptedApiSecret = Crypto.DecryptStringAES(authTO.ApiSecret);
            return authTO != null ? new AuthBO(anExchange, aUsername, decryptedApiKey, decryptedApiSecret, authTO.ApiSecret) : null;
        }

        public static AuthBO New(string anExchange, string aUsername, string anApiKey, string anApiSecret, string aMemo) {
            var decryptedApiKey = Crypto.EncryptStringAES(anApiKey);
            var decryptedApiSecret = Crypto.EncryptStringAES(anApiSecret);
            return new AuthBO(anExchange, aUsername, decryptedApiKey, decryptedApiSecret, aMemo);
        }
        private AuthBO(string anExchange, string aUsername, string anApiKey, string anApiSecret, string aMemo) {
            Exchange = anExchange;
            Username = aUsername;
            ApiKey = anApiKey;
            ApiSecret = anApiSecret;
            Memo = aMemo;
        }
        public override void Delete() {
            throw new NotImplementedException();
        }

        public override AuthBO Get() {
            throw new NotImplementedException();
        }

        public override void Save() {
            var encryptedApiKey = Crypto.EncryptStringAES(ApiKey);
            var encryptedApiSecret = Crypto.EncryptStringAES(ApiSecret);
            var authTo = AuthTO.New(Exchange, Username, encryptedApiKey, encryptedApiSecret, Memo);
            var authDAO = new AuthDAO();
            authDAO.Insert(authTo);
        }

        public override void Update() {
            throw new NotImplementedException();
        }
    }
}
