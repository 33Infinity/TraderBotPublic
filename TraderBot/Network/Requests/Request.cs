using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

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

        public static WebRequest CreateHeaderLessRequest(string aUrl, string aRequestMethod) {
            var request = WebRequest.Create(aUrl) as HttpWebRequest;
            Debug.Assert(request != null, nameof(request) + " != null");
            request.Method = aRequestMethod;
            return request;
        }

        public static WebRequest CreateFormEncodedRequest(string aUrl, string aRequestMethod) {
            var request = WebRequest.Create(aUrl) as HttpWebRequest;
            Debug.Assert(request != null, nameof(request) + " != null");
            request.Method = aRequestMethod;
            request.Headers["Content-Type"] = "application/x-www-form-urlencoded";
            return request;
        }

        public static void AddHeader(WebRequest aRequest, string aHeaderName, string aHeaderValue) => aRequest.Headers[aHeaderName] = aHeaderValue;

        public static async Task<T> Get<T>(WebRequest aRequest) {
            try {
                string respbody;
                await using (var resp = (await aRequest.GetResponseAsync()).GetResponseStream()) {
                    var respR = new StreamReader(resp ?? throw new InvalidOperationException());
                    respbody = await respR.ReadToEndAsync();
                }
                return JsonSerializer.Deserialize<T>(respbody);
            } catch (Exception ex) {
                Console.WriteLine(ex.Message);
                Console.Write($"Web request exception occurred in ${typeof(T)} exchange");
            }
            return default;
        }

        public static async Task<string> Get(WebRequest aRequest) {
            try {
                string respbody;
                await using (var resp = (await aRequest.GetResponseAsync()).GetResponseStream()) {
                    var respR = new StreamReader(resp ?? throw new InvalidOperationException());
                    return await respR.ReadToEndAsync();
                }
            }
            catch (Exception ex) {
                Console.WriteLine(ex.Message);
            }
            return default;
        }

        public static async Task<string> Get(string url, Dictionary<string, string> headers = null) {
            using (var httpClient = new HttpClient()) {
                try {
                    // Add headers if provided
                    if (headers != null) {
                        foreach (var header in headers) {
                            httpClient.DefaultRequestHeaders.Add(header.Key, header.Value);
                        }
                    }

                    // Send the GET request
                    var response = await httpClient.GetAsync(url);

                    // Ensure the response was successful
                    response.EnsureSuccessStatusCode();

                    // Read and return the response content
                    return await response.Content.ReadAsStringAsync();
                }
                catch (HttpRequestException ex) {
                    return default;
                }
                catch (Exception ex) {
                    return default;
                }
            }
        }


        public static async Task<T> Post<T>(WebRequest aRequest, string aBody) {
            try {
                await using (var streamWriter = new StreamWriter(await aRequest.GetRequestStreamAsync())) {
                    await streamWriter.WriteAsync(aBody);
                }

                var httpResponse = (HttpWebResponse) await aRequest.GetResponseAsync();
                using (var streamReader = new StreamReader(httpResponse.GetResponseStream() ?? throw new InvalidOperationException())) {
                    var result = await streamReader.ReadToEndAsync();
                    return JsonSerializer.Deserialize<T>(result);
                }
            } catch (Exception ex) {
                Console.WriteLine(ex.Message);
                Console.Write($"Web request exception occurred in ${typeof(T)} exchange");
                throw;
            }
        }

        public static async Task<string> Post(string aUrl, FormUrlEncodedContent someContent) {
            try {
                var client = new HttpClient();
                var response = client.PostAsync(aUrl, someContent).GetAwaiter().GetResult();
                return await response.Content.ReadAsStringAsync();
            }
            catch (Exception ex) {
                Console.WriteLine(ex.Message);
                throw;
            }
        }

        public static async Task<string> PostWithBasic(string aUrl, FormUrlEncodedContent someContent, string aBasicHeaderString) {
            try {
                var client = new HttpClient();
                client.DefaultRequestHeaders.Add("Authorization", "Basic " + aBasicHeaderString);
                var response = client.PostAsync(aUrl, someContent).GetAwaiter().GetResult();
                return await response.Content.ReadAsStringAsync();
            }
            catch (Exception ex) {
                Console.WriteLine(ex.Message);
                throw;
            }
        }

        public static async Task<T> Get<T>(WebRequest aRequest, string aStringToRemove) {
            try {
                string respbody;
                await using (var resp = (await aRequest.GetResponseAsync()).GetResponseStream()) {
                    var respR = new StreamReader(resp ?? throw new InvalidOperationException());
                    respbody = await respR.ReadToEndAsync();
                }
                return JsonSerializer.Deserialize<T>(respbody.Replace(aStringToRemove, ""));
            } catch {
                Console.Write($"Web request exception occurred in ${typeof(T)} exchange");
            }
            return default;
        }

        public static async Task<string> PostWithAuth(
    string url, string body, string apiKey, string mediaType,
    TimeSpan? timeout = null, bool throwOnNonSuccess = false) {
            // Reuse a static HttpClient or IHttpClientFactory in real apps to avoid socket exhaustion.
            using var client = new HttpClient();
            if (timeout.HasValue)
                client.Timeout = timeout.Value; // client-side overall timeout

            using var req = new HttpRequestMessage(HttpMethod.Post, url) {
                Content = new StringContent(body, Encoding.UTF8, mediaType)
            };
            req.Headers.Authorization = new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", apiKey);

            try {
                using var cts = timeout.HasValue
                    ? new CancellationTokenSource(timeout.Value) // optional: per-call token
                    : new CancellationTokenSource();

                using var resp = await client.SendAsync(req, cts.Token).ConfigureAwait(false);

                if (throwOnNonSuccess)
                    resp.EnsureSuccessStatusCode(); // converts 4xx/5xx to exceptions

                // If you want headers-only first, use ResponseHeadersRead and then ReadAsStringAsync.
                var payload = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                return payload;
            }
            catch (TaskCanceledException ex) when (!string.IsNullOrEmpty(ex.Message)) {
                // Usually indicates HttpClient timeout or caller cancellation.
                // You can log/branch on timeout vs external cancel if you pass your own token.
                Debug.WriteLine($"HTTP timeout or canceled: {ex.Message}");
                return "";
            }
            catch (HttpRequestException ex) {
                // Network errors, DNS failures, TLS issues, etc.
                Debug.WriteLine($"HTTP request error: {ex.Message}");
                return "";
            }
            catch (Exception ex) {
                Debug.WriteLine($"Unexpected error: {ex.Message}");
                return "";
            }
        }

    }
}