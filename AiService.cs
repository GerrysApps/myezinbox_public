using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using OpenAI.Chat;
using System.ClientModel;
using OpenAI;

namespace HardMail
{
    internal class AiService
    {
        public static readonly string vulcan = 
@"You are a professional editor and email assistant.
Optimize the following incoming email for efficient reading. 
Remove disclaimers, emotion, signatures, legal notices.
Present the information in an easy to reference format with bullet points, short summaries, etc.
Do not add additional information or your own comments.";

        public static readonly string grammerly = 
@"You are a professional editor and email assistant.
Your task is to refine a user-provided email and return a final, ready-to-send version.
Correct any spelling, grammar, punctuation, or formatting errors.
Ensure the tone is professional, courteous, and polite.
Preserve the writer’s original voice and personality.
Do not add your own comments";

        private readonly ChatClient _client;
        private readonly string _model = "gpt-5-mini";

        private static string _cachedLocalModel = null;
        internal static string LocalModel => _cachedLocalModel;

        internal AiService()
        {
            string tmp = "HardMailAI";
            Codec codec = new Codec($"{tmp}.apikey");
            int selected = (int)Reggy.GetDoubleValue("apiprovider");
            if (selected < 0 || selected > 3)
            {
                selected = 0; // fallback if provider index is out of range
                Reggy.SetValue("apiprovider", selected);
            }

            OpenAIClientOptions oops = new OpenAIClientOptions();
            string encrypted = string.Empty;

            if (selected != 2) // Jan.ai (local) doesn't use an encrypted key
            {
                encrypted = Reggy.GetStringValue($"apikey.{selected}");
                if (string.IsNullOrEmpty(encrypted))
                {
                    return; // Leaves _client = null (will throw clear error on use)
                }
            }

            // Default model per provider
            string modelName = selected switch
            {
                0 => _model,                  // OpenAI / ChatGPT
                1 => "deepseek-chat",         // DeepSeek
                2 => _cachedLocalModel ?? "auto", // placeholder until discovered
                3 => "openrouter/free",       // OpenRouter Free
                _ => _model,
            };

            switch (selected)
            {
                case 0: // ChatGPT
                    _client = new ChatClient(model: modelName, codec.Decrypt(encrypted));
                    break;
                case 1: // DeepSeek
                    oops.Endpoint = new Uri("https://api.deepseek.com/v1");
                    ApiKeyCredential deepseek = new ApiKeyCredential(codec.Decrypt(encrypted));
                    _client = new ChatClient(modelName, deepseek, oops);
                    break;
                case 2: // Jan.ai / Custom
                    string localUrl = Reggy.GetStringValue("janaiserverurl");
                    if (string.IsNullOrEmpty(localUrl))
                    {
                        localUrl = "http://127.0.0.1:1337/v1";
                    }
                    oops.Endpoint = new Uri(localUrl);
                    ApiKeyCredential janai = new ApiKeyCredential("nokey4u");
                    _client = new ChatClient(modelName, janai, oops);
                    break;
                case 3: // OpenRouter Free
                    oops.Endpoint = new Uri("https://openrouter.ai/api/v1");
                    ApiKeyCredential openrouterk = new ApiKeyCredential(codec.Decrypt(encrypted));
                    _client = new ChatClient(modelName, openrouterk, oops);
                    break;
            }
        }

        /// <summary>
        /// Creates an AiService, discovering the local model first if needed.
        /// </summary>
        internal static async Task<AiService> CreateAsync()
        {
            if (_cachedLocalModel == null)
            {
                int selected = (int)Reggy.GetDoubleValue("apiprovider");
                if (selected == 2)
                {
                    _cachedLocalModel = await LocalModelDiscovery.DiscoverModelAsync();
                    if (_cachedLocalModel == null)
                        Logger.Instance.Error("Could not discover local model — server may not be running");
                }
            }
            return new AiService();
        }

        private async Task<string> CallChatClientAsync(List<ChatMessage> messages, string failMessage = "Sorry, AI failed to process the email")
        {
            if (_client == null)
            {
                throw new InvalidOperationException("AI service is not configured. Please check your API key in Settings.");
            }

            ChatCompletion completion = await _client.CompleteChatAsync(messages);
            if (completion == null || completion.Content == null || completion.Content.Count < 1)
            {
                return failMessage;
            }

            return Util.CleanChatResponse(completion.Content[0].Text);
        }

        internal async Task<string> ProcessEmail(string content, string customPrompt = null)
        {
            var systemPrompt = string.IsNullOrEmpty(customPrompt) ? vulcan : customPrompt;
            var suffix = "Format the response as a simple HTML snippet only, DO NOT return a full HTML document.";
            var prompt = $"{systemPrompt} {suffix} Email follows: {content}";

            var messages = new List<ChatMessage> {
                new UserChatMessage(prompt)
            };

            return await CallChatClientAsync(messages);
        }

        internal async Task<string> FixCrappyEmail(string text, string prompt)
        {
            var fixhtml = "Output only the HTML snippet of the final email (no explanations or extra text).";
            var messages = new List<ChatMessage> {
                new UserChatMessage($"{prompt} {fixhtml} Email follows: {text}")
            };

            return await CallChatClientAsync(messages);
        }

        internal async Task<string> AskQuestion(string prompt, string question, bool? hardmailai = false)
        {
            if (string.IsNullOrEmpty(prompt) || prompt.Length < 10)
            {
                prompt = "I am an intelligent adult with lots of life experience. Make your answer brief and to the point, and do not include disclaimers.";
            }

            var messages = new List<ChatMessage> {
                new UserChatMessage($"{prompt} Question follows: {question}")
            };

            try
            {
                return await CallChatClientAsync(messages, "Sorry, ChatGPT failed to process the email");
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
                return string.Empty;
            }
        }
    }
}
