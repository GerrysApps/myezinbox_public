using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using System.Net.Http;
using Newtonsoft.Json;
using System.Diagnostics;

// https://curl.olsh.me/    curl to csharp
// https://www.freeformatter.com/java-dotnet-escape.html   get rid of stupid \" crap

namespace HardMail
{
    public partial class Datum
    {
        [JsonProperty("id")]
        public string Id { get; set; }

        [JsonProperty("created")]
        public long Created { get; set; }

        [JsonProperty("owned_by")]
        public string OwnedBy { get; set; }
    }

    public partial class ChatGPTModels
    {
        [JsonProperty("object")]
        public string Object { get; set; }

        [JsonProperty("data")]
        public Datum[] Data { get; set; }
    }

    // TODO wrap this in try/catches
    internal class Httper
    {
        private static readonly HttpClient client = new HttpClient();

        internal static async Task<string> GetAsync(string url)
        {
            HttpResponseMessage response = await client.GetAsync(url);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync();
        }

        internal static async Task<string> PostAsync(string url, string json)
        {
            HttpContent content = new StringContent(json, Encoding.UTF8, "application/json");
            HttpResponseMessage response = await client.PostAsync(url, content);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsStringAsync();
        }

        internal async Task<string> Curl<T>(string url, string json, Dictionary<string, string> headers, bool post = true)
        {
            HttpContent content = null;

            // do not include Content-Type
            foreach (var header in headers)
                client.DefaultRequestHeaders.Add(header.Key, header.Value);

            HttpResponseMessage response;
            if (post)
            {
                if (!string.IsNullOrEmpty(json))
                    content = new StringContent(json, Encoding.UTF8, "application/json");
                response = await client.PostAsync(url, content);
            }
            else
                response = await client.GetAsync(url);

            response.EnsureSuccessStatusCode();

            // Read the response as a string
            var responseString = await response.Content.ReadAsStringAsync();

            return responseString;
        }

        internal void test()
        {
            testjan();
        }

        internal async void testjan()
        {
        }

        internal async void testchat()
        {
            var helper = new Httper();

            string tmp = "myezinbox";
            Codec codec = new Codec($"{tmp}.apikey");
            var encr = Reggy.GetStringValue("apikey");
            var key = codec.Decrypt(encr);

            var headers = new Dictionary<string, string> {
                { "Authorization", "Bearer " + key }
            };

            // curl https://api.openai.com/v1/models -H "Authorization: Bearer
            var modelUrl = "https://api.openai.com/v1/models";

            var jsonstring = await helper.Curl<dynamic>(modelUrl, null, headers, false);
            // var responseObject = JsonConvert.DeserializeObject<T>(responseString);

            var models = JsonConvert.DeserializeObject<ChatGPTModels>(jsonstring);

            var time_t = Util.unix2DateTime(models.Data[0].Created);

            var jsonObject = new
            {
                model = "gpt-3.5-turbo",
                messages = new List<object> {
                    new { role = "system", content = "You are a smart AI." },
                    new { role = "user", content = "what year was Elvis born and where" }
                }
            };

            string url = "https://api.openai.com/v1/chat/completions";
            var json = JsonConvert.SerializeObject(jsonObject);
            var result = await helper.Curl<dynamic>(url, json, headers);
        }
    }
}
