using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Input;
using System.Windows;
using Newtonsoft.Json.Linq;

namespace HardMail
{
    // yes this is used by JanAI.cs
    internal class RustfulSave
    {
        string ip = "http://127.0.0.1:1337";
        string path = "/v1/chat/completions";

        // const string model = "llama3.2-1b-instruct";
        // old, worked "Trinity-v1.2 7B Q4"

        /*
        async internal void test()
        {
            try
            {
                GetModelsAsync(); //  "Trinity-v1.2 7B Q4"); // async, not waiting
                MakeRequest(model, ip + path);
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
            }
        }
        */

        protected static async void MakeRequest(string model = "llama3.2-1b-instruct", string url = "http://127.0.0.1:1337/v1/chat/completions")
        {
            // most of these fields can be left as is
            string json = @"{ `messages`: 
                [ { `role`: `system`, `content`: `PROMPT` }, 
                  { `role`: `user`, `content`: `QUERY` } ], 
                `model`: `MODEL`, `stream`: false, `max_tokens`: TOKENS, 
                `frequency_penalty`: 0, `presence_penalty`: 0, `temperature`: 0.0, `top_p`: 0.95 }";

            json = json.Replace("PROMPT", "You are a helpful assistant");
            json = json.Replace("MODEL", model);
            json = json.Replace("QUERY", "What year was Elvis born");
            json = json.Replace("TOKENS", "4096");

            // why do I bother with this?
            json = json.Replace("\r\n", " ");
            json = json.Replace("`", "\"");

            string response = string.Empty;
            try
            {
                Mouse.OverrideCursor = Cursors.Wait;
                response = await Httper.PostAsync(url, json);
                Debug.WriteLine(response);
                Mouse.OverrideCursor = Cursors.Arrow;
            }
            catch (Exception ex)
            {
                Debug.WriteLine(ex.Message);
                MessageBox.Show(ex.Message);
                return;
            }

            JObject jsono = JObject.Parse(response);

            string firstResponse = jsono["choices"][0]["message"]["content"].ToString().Replace("<|eot_id|>", string.Empty);
            Debug.WriteLine($"First Response: {firstResponse}");

            int totalTokens = jsono["usage"]["total_tokens"].ToObject<int>();
            Debug.WriteLine($"Total Tokens: {totalTokens}");

            MessageBox.Show($"{firstResponse}, Tokens required: {totalTokens}, Number of responses: {jsono["choices"].Count()}", "Test results");

            // curl -X 'POST' 'http://localhost:1337/v1/chat/completions' -H 'accept: application/json' -H 'Content-Type: application/json' -d 
        }
        /*
        */

        protected static async void GetModels() // string ai = "Trinity-v1.2 7B Q4")
        {
            var models = await Httper.GetAsync("http://localhost:1337/v1/models");
            Debug.WriteLine(models);

            var json = JToken.Parse(models);

            Dictionary<string, int> modelTokens = new Dictionary<string, int>();

            foreach (JToken dataToken in json.SelectTokens("data[*]"))
            {
                string name = dataToken.SelectToken("name")?.ToString();
                string model = dataToken.SelectToken("model")?.ToString();
                int maxTokens = dataToken.SelectToken("max_tokens")?.ToObject<int>() ?? 0;
                Debug.WriteLine($"Model: {model}, MaxTokens: {maxTokens}");
                modelTokens[model] = maxTokens;
            }

//            if (modelTokens.ContainsKey(model))
//                Debug.WriteLine($"Model: {modelTokens[model]}");
        }
        /*
        */

        protected Dictionary<string, string> ProcessFields(string fileContents, List<string> labels)
        {
            var results = new Dictionary<string, string>();
            var json = JToken.Parse(fileContents);

            foreach (var label in labels)
            {
                foreach (JToken token in json.SelectTokens($"..{label}"))
                {
                    if (token.Parent is JProperty property)
                    {
                        results.Add(property.Name, property.Value.ToString());
                    }
                }
            }

            return results;
        }
    }
}
