using System;
using System.Threading.Tasks;
using Newtonsoft.Json;

namespace HardMail
{
    /// <summary>
    /// Discovers the model running on a local OpenAI-compatible server (Jan.ai, LM Studio, Ollama, etc.)
    /// by querying GET /v1/models (or /models if the base URL already includes /v1).
    /// </summary>
    internal class LocalModelDiscovery
    {
        /// <summary>
        /// Queries the server and returns the first model ID found, or null on failure.
        /// </summary>
        internal static async Task<string> DiscoverModelAsync(string baseUrl = null)
        {
            try
            {
                if (string.IsNullOrEmpty(baseUrl))
                {
                    baseUrl = Reggy.GetStringValue("janaiserverurl");
                    if (string.IsNullOrEmpty(baseUrl))
                        baseUrl = "http://127.0.0.1:1337/v1";
                }

                // Normalize: strip trailing slash
                baseUrl = baseUrl.TrimEnd('/');

                // Build the models endpoint
                string modelsUrl;
                if (baseUrl.EndsWith("/v1", StringComparison.OrdinalIgnoreCase))
                    modelsUrl = baseUrl + "/models";
                else
                    modelsUrl = baseUrl + "/v1/models";

                var json = await Httper.GetAsync(modelsUrl);
                var result = JsonConvert.DeserializeObject<ChatGPTModels>(json);

                if (result?.Data != null && result.Data.Length > 0)
                    return result.Data[0].Id;
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("LocalModelDiscovery failed: " + ex.Message);
            }

            return null;
        }
    }
}
