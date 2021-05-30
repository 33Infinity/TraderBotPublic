using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text.Json;

namespace Trader.Network.Requests {
    public static class Request {
        internal static readonly string UserAgent =
            $"{AssemblyVersionInformation.AssemblyProduct}/{AssemblyVersionInformation.AssemblyVersion} ({AssemblyVersionInformation.AssemblyTitle}; {AssemblyVersionInformation.AssemblyDescription})";

        public static WebRequest CreateRequest(string aUrl, string aRequestMethod) {
            var request = WebRequest.Create(aUrl) as HttpWebRequest;
            Debug.Assert(request != null, nameof(request) + " != null");
            request.Method = aRequestMethod;
            request.Headers["Content-Type"] = "application/json";
            request.Headers["User-Agent"] = UserAgent;
            return request;
        }

        public static void AddHeader(WebRequest aRequest, string aHeaderName, string aHeaderValue) => aRequest.Headers[aHeaderName] = aHeaderValue;

        public static T Get<T>(WebRequest aRequest) {
            string respbody = null;
            using (var resp = aRequest.GetResponse().GetResponseStream()) {
                var respR = new StreamReader(resp);
                respbody = respR.ReadToEnd();
            }
            return JsonSerializer.Deserialize<T>(respbody);
        }

        public static T Get<T>(WebRequest aRequest, string aStringToRemove) {
            string respbody = null;
            using (var resp = aRequest.GetResponse().GetResponseStream()) {
                var respR = new StreamReader(resp);
                respbody = respR.ReadToEnd();
            }
            return JsonSerializer.Deserialize<T>(respbody.Replace(aStringToRemove, ""));
        }
    }
}