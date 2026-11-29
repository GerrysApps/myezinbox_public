using System;
using System.IO;
using System.Net.Http;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Interop;

namespace HardMail
{
    internal static class ClientIdProvider
    {
        private const string RemoteUrl = "https://gerrysapps.com/myezinbox/appid";

        public static async Task<string> GetClientIdAsync()
        {
            // 1. try local cache
            // TODO use ProtectedData to encrypt/decrypt
            var appid = Reggy.GetStringValue("AppID");
            if (!String.IsNullOrWhiteSpace(appid))
                return appid;

            // 2. try remote fetch
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
                using var resp = await http.GetAsync(RemoteUrl).ConfigureAwait(false);
                if (resp.IsSuccessStatusCode)
                {
                    var content = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                    string id = content?.Trim(' ', '\n', '\r', '"');
                    if (!string.IsNullOrWhiteSpace(id) && IsValidClientId(id))
                    {
                        Reggy.SetValue("AppID", id);
                        return id;
                    }
                }
            }
            catch
            {
                // TODO need to popup a warning message
            }

            // TODO need to popup a warning message
            MainWindow.Instance.TitleMessageThreadSafe("Unable to access Microsoft at the moment, try again later", tooltip: true, timestamp: true);
            return "";
        }

        // sync helper for code that uses GetAwaiter().GetResult()
        public static string GetClientId()
        {
            return GetClientIdAsync().GetAwaiter().GetResult();
        }

        private static bool IsValidClientId(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return false;
            // Most App IDs are GUIDs, validate that shape
            return Guid.TryParse(id, out _);
        }
    }
}