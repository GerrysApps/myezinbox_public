using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using OpenAI.Chat;
using System.ClientModel;
using System.ClientModel.Primitives;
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

        public class OpenRouterModelOption
        {
            public string Id { get; set; }
            public string DisplayName { get; set; }
            public bool IsFree { get; set; }
            public override string ToString() => DisplayName;
        }

        internal const int OpenRouterProviderIndex = 3;
        internal const string DefaultOpenRouterModel = "openrouter/auto";
        internal const string CustomModelId = "custom";

        internal static readonly List<OpenRouterModelOption> OpenRouterModels = new List<OpenRouterModelOption>
        {
            new OpenRouterModelOption { Id = "openrouter/auto", DisplayName = "Auto (Paid — Best Available)", IsFree = false },
            new OpenRouterModelOption { Id = "openai/gpt-5-mini", DisplayName = "OpenAI: GPT-5 Mini (Paid)", IsFree = false },
            new OpenRouterModelOption { Id = "openai/gpt-4o-mini", DisplayName = "OpenAI: GPT-4o Mini (Paid)", IsFree = false },
            new OpenRouterModelOption { Id = "google/gemini-2.5-flash", DisplayName = "Google: Gemini 2.5 Flash (Paid)", IsFree = false },
            new OpenRouterModelOption { Id = "google/gemini-2.5-flash-lite", DisplayName = "Google: Gemini 2.5 Flash Lite (Paid — Low Cost)", IsFree = false },
            new OpenRouterModelOption { Id = "anthropic/claude-haiku-4.5", DisplayName = "Anthropic: Claude Haiku 4.5 (Paid)", IsFree = false },
            new OpenRouterModelOption { Id = "deepseek/deepseek-chat", DisplayName = "DeepSeek: DeepSeek Chat (Paid — Low Cost)", IsFree = false },
            new OpenRouterModelOption { Id = "openrouter/free", DisplayName = "Auto (Free — Rate-Limited)", IsFree = true },
            new OpenRouterModelOption { Id = CustomModelId, DisplayName = "Custom Model...", IsFree = false },
        };

        private sealed class OpenRouterHeadersPolicy : PipelinePolicy
        {
            public override void Process(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
            {
                AddHeaders(message);
                ProcessNext(message, pipeline, currentIndex);
            }

            public override ValueTask ProcessAsync(PipelineMessage message, IReadOnlyList<PipelinePolicy> pipeline, int currentIndex)
            {
                AddHeaders(message);
                return ProcessNextAsync(message, pipeline, currentIndex);
            }

            private static void AddHeaders(PipelineMessage message)
            {
                message.Request.Headers.Set("HTTP-Referer", "https://gerrysapps.com/myezinbox");
                message.Request.Headers.Set("X-Title", "myezinbox");
            }
        }

        private readonly ChatClient _client;
        private readonly string _model = "gpt-5-mini";
        private readonly string _activeModel;

        internal string ActiveModel => _activeModel;

        private static string _cachedLocalModel = null;
        internal static string LocalModel => _cachedLocalModel;

        internal static string GetSelectedModel()
        {
            string selected = Reggy.GetStringValue("openrouter.model");
            if (string.IsNullOrWhiteSpace(selected))
            {
                return DefaultOpenRouterModel;
            }

            selected = selected.Trim();
            if (string.Equals(selected, CustomModelId, StringComparison.OrdinalIgnoreCase))
            {
                string custom = Reggy.GetStringValue("openrouter.custom_model")?.Trim();
                return string.IsNullOrEmpty(custom) ? string.Empty : custom;
            }

            return selected;
        }

        internal AiService()
        {
            _activeModel = GetSelectedModel();
            _client = CreateClient();
        }

        private ChatClient CreateClient()
        {
            if (string.IsNullOrEmpty(_activeModel))
            {
                return null;
            }

            string tmp = "HardMailAI";
            Codec codec = new Codec($"{tmp}.apikey");

            string encrypted = Reggy.GetStringValue($"apikey.{OpenRouterProviderIndex}");
            if (string.IsNullOrEmpty(encrypted))
            {
                return null; // Leaves _client = null (will throw clear error on use)
            }

            string decrypted = codec.Decrypt(encrypted);
            if (string.IsNullOrEmpty(decrypted))
            {
                return null;
            }

            OpenAIClientOptions oops = new OpenAIClientOptions
            {
                Endpoint = new Uri("https://openrouter.ai/api/v1")
            };
            oops.AddPolicy(new OpenRouterHeadersPolicy(), PipelinePosition.PerCall);
            ApiKeyCredential openrouterk = new ApiKeyCredential(decrypted);
            return new ChatClient(_activeModel, openrouterk, oops);
        }

        private ChatClient CreateClient_old()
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
                    return null; // Leaves _client = null (will throw clear error on use)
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
                    return new ChatClient(model: modelName, codec.Decrypt(encrypted));
                case 1: // DeepSeek
                    oops.Endpoint = new Uri("https://api.deepseek.com/v1");
                    ApiKeyCredential deepseek = new ApiKeyCredential(codec.Decrypt(encrypted));
                    return new ChatClient(modelName, deepseek, oops);
                case 2: // Jan.ai / Custom
                    string localUrl = Reggy.GetStringValue("janaiserverurl");
                    if (string.IsNullOrEmpty(localUrl))
                    {
                        localUrl = "http://127.0.0.1:1337/v1";
                    }
                    oops.Endpoint = new Uri(localUrl);
                    ApiKeyCredential janai = new ApiKeyCredential("nokey4u");
                    return new ChatClient(modelName, janai, oops);
                case 3: // OpenRouter Free
                    oops.Endpoint = new Uri("https://openrouter.ai/api/v1");
                    ApiKeyCredential openrouterk = new ApiKeyCredential(codec.Decrypt(encrypted));
                    return new ChatClient(modelName, openrouterk, oops);
            }

            return null;
        }

        internal static Task<AiService> CreateAsync()
        {
            return Task.FromResult(new AiService());
        }

        /// <summary>
        /// Creates an AiService, discovering the local model first if needed.
        /// </summary>
        internal static async Task<AiService> CreateAsync_old()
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
                if (string.IsNullOrEmpty(_activeModel))
                {
                    throw new InvalidOperationException("No OpenRouter model is configured. Please select a model or enter a custom model ID in Settings.");
                }
                throw new InvalidOperationException("AI service is not configured. Please check your OpenRouter API key in Settings.");
            }

            try
            {
                ChatCompletion completion = await _client.CompleteChatAsync(messages);
                if (completion == null || completion.Content == null || completion.Content.Count < 1)
                {
                    return failMessage;
                }

                return Util.CleanChatResponse(completion.Content[0].Text);
            }
            catch (ClientResultException ex)
            {
                if (ex.Status == 402)
                {
                    throw new InvalidOperationException($"OpenRouter returned 402 (Insufficient credits) for '{_activeModel}'. Add credits at openrouter.ai or select Auto (Free) in Settings.", ex);
                }
                if (ex.Status == 429)
                {
                    throw new InvalidOperationException($"OpenRouter rate-limited '{_activeModel}' (429). Try again shortly or choose a paid model in Settings.", ex);
                }
                throw new InvalidOperationException($"OpenRouter error ({ex.Status}) for '{_activeModel}': {ex.Message}", ex);
            }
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
                return await CallChatClientAsync(messages, "Sorry, AI failed to process the email");
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message);
                return string.Empty;
            }
        }
    }
}
