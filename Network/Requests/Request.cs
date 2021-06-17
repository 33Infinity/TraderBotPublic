using System;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Text.Json;

namespace Trader.Network.Requests {
    public static class Request {
        internal static readonly string UserAgent =
            $"{AssemblyVersionInformation.AssemblyProduct}/{AssemblyVersionInformation.AssemblyVersion} ({AssemblyVersionInformation.AssemblyTitle}; {AssemblyVersionInformation.AssemblyDescription})";

        public static WebRequest CreateRequestWithAgent(string aUrl, string aRequestMethod) {
            var request = CreateRequest(aUrl, aRequestMethod);
            request.Headers["User-Agent"] = UserAgent;
            request.Headers["Content-Length"] = "0";
            return request;
        }

        public static WebRequest CreateRequest(string aUrl, string aRequestMethod) {
            var request = WebRequest.Create(aUrl) as HttpWebRequest;
            Debug.Assert(request != null, nameof(request) + " != null");
            request.Method = aRequestMethod;
            request.Headers["Content-Type"] = "application/json";
            return request;
        }

        public static void AddHeader(WebRequest aRequest, string aHeaderName, string aHeaderValue) => aRequest.Headers[aHeaderName] = aHeaderValue;

        public static T Get<T>(WebRequest aRequest) {
            try {
                string respbody = null;
                using (var resp = aRequest.GetResponse().GetResponseStream()) {
                    var respR = new StreamReader(resp);
                    respbody = respR.ReadToEnd();
                }
                return JsonSerializer.Deserialize<T>(respbody);
            } catch (Exception ex) {
                Console.WriteLine(ex.Message);
                Console.Write($"Web request exception occurred in ${typeof(T)} exchange");
            }
            return default;
        }

        public static T Post<T>(WebRequest aRequest, string aBody) {
            try {
                using (var streamWriter = new StreamWriter(aRequest.GetRequestStream())) {
                    streamWriter.Write(aBody);
                }

                var httpResponse = (HttpWebResponse) aRequest.GetResponse();
                using (var streamReader = new StreamReader(httpResponse.GetResponseStream())) {
                    var result = streamReader.ReadToEnd();
                    return JsonSerializer.Deserialize<T>(result);
                }
            } catch (Exception ex) {
                Console.WriteLine(ex.Message);
                Console.Write($"Web request exception occurred in ${typeof(T)} exchange");
                throw;
            }
        }

        public static T Get<T>(WebRequest aRequest, string aStringToRemove) {
            try {
                string respbody = null;
                using (var resp = aRequest.GetResponse().GetResponseStream()) {
                    var respR = new StreamReader(resp);
                    respbody = respR.ReadToEnd();
                }
                return JsonSerializer.Deserialize<T>(respbody.Replace(aStringToRemove, ""));
            } catch {
                Console.Write($"Web request exception occurred in ${typeof(T)} exchange");
            }
            return default;
        }
    }
}