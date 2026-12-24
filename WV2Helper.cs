using System;
using System.Diagnostics;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Text.RegularExpressions;
using Microsoft.Web.WebView2.Wpf;

// users can get from here: TODO add to Help
// https://developer.microsoft.com/en-us/microsoft-edge/webview2?form=MA13LH#download-section

namespace HardMail
{
    internal class WV2Helper
    {
        internal static void OpenWV2Window(PkeeMail pkee, double height, double width)
        {
            Window newWindow = new Window();
            newWindow.Height = height;
            newWindow.Width = width;
            newWindow.Title = pkee.subject;

            var path = HATHelper.Prepare4BrowserNavigate(pkee);
            var uri = new Uri($"file://{path}");

            WebView2 newWebView = new WebView2();
            newWebView.Source = uri; //  new Uri($"file://{Util.MyFolder()}w wwroot/help.html");
            newWindow.Content = newWebView;
            newWindow.Show();
        }

        internal static void Navigate2(WebView2 wv2, string file)
        {
//?         if (string.IsNullOrEmpty(_pkee.html) && string.IsNullOrEmpty(_pkee.text))

            if (wv2.CoreWebView2 != null)
                wv2.CoreWebView2.Navigate(file);
            else
            {
                // mother why does this happen?
                Logger.Instance.Error("Navigate failed, CoreWebView2 is null");

                System.Timers.Timer timer = new System.Timers.Timer(999);
                timer.Elapsed += async (sender, args) =>
                {
                    timer.Stop();
                    wv2.Dispatcher.Invoke(() =>
                    {
                        if (wv2.CoreWebView2 != null)
                            wv2.CoreWebView2.Navigate(file);
                        else
                            Logger.Instance.Error("Navigate failed, CoreWebView2 is still null");
                            // MessageBox.Show($"Failed to load browser; use Feedback (see Settings) and tell Gerry to \"increase the timer\"");
                    });
                };
                timer.Start();
            }

        }

        internal static async void ExecuteScript(WebView2 wv2, string script)
        {
            await wv2.CoreWebView2.ExecuteScriptAsync(script);
        }

        internal static async void SetContent(WebView2 _bowser, string content)
        {
            {
                // nope await IsTinyLoaded();
                var script = $"tinymce.activeEditor.setContent('{content}')";

                System.Timers.Timer timer = new System.Timers.Timer(500); // ... 250 failed, 300 failed, works on retry
                timer.Elapsed += async (sender, args) =>
                {
                    // TODO?? is there someway to verify it worked???
                    timer.Stop();
                    Application.Current.Dispatcher.Invoke(() =>
                    {
                        _bowser.ExecuteScriptAsync(script);
                    });
                };
                timer.Start();
            }
        }

        // do not go over 'max'
        internal static void IncreaseHeight(WebView2 wv2, double max)
        {
            double newHeight = Math.Min(wv2.ActualHeight + 185, max);
            wv2.Height = newHeight;
        }

        internal static async Task<string?> GetQuillContent(WebView2 wv2, PkeeMail pkee)
        {
            try
            {
                var script = "getQuillHtml();";
                string encoded = await wv2.ExecuteScriptAsync(script);
                if (encoded == null || encoded.Equals("null"))
                    return null;
                encoded = encoded.Substring(1, encoded.Length - 2); // remove leading and trailing double quote
                byte[] data = Convert.FromBase64String(encoded);
                string html = Encoding.UTF8.GetString(data);
                return html;
            }
            catch (Exception ex)
            {
                MessageBox.Show("darn"); // TODO
                Logger.Instance.Error("GetQuillContent Failed " + ex.Message);
                return ex.Message + "<br>" + pkee.html;
            }
        }

        internal static async Task<bool> SetContentAsync(WebView2 wv2, string content, int maxWaitMs = 5000)
        {
            if (wv2 == null)
                return false;

            string encoded = JsonSerializer.Serialize(content ?? string.Empty);
            string script =
                "(function() {" +
                "  if (typeof tinymce !== 'undefined' && tinymce.activeEditor && tinymce.activeEditor.initialized) {" +
                $"    tinymce.activeEditor.setContent({encoded});" +
                "    return true;" +
                "  }" +
                "  return false;" +
                "})();";

            var stopwatch = Stopwatch.StartNew();
            while (stopwatch.ElapsedMilliseconds < maxWaitMs)
            {
                try
                {
                    if (wv2.CoreWebView2 != null)
                    {
                        string result = await wv2.CoreWebView2.ExecuteScriptAsync(script);
                        if (string.Equals(result, "true", StringComparison.OrdinalIgnoreCase))
                            return true;
                    }
                }
                catch (Exception ex)
                {
                    Logger.Instance.Error("SetContentAsync failed: " + ex.Message);
                    return false;
                }

                await Task.Delay(100);
            }

            Logger.Instance.Error("SetContentAsync timed out waiting for TinyMCE to initialize");
            return false;
        }

        internal static async Task<string> TryGetTinyContentAsync(WebView2 wv2, int timeoutMs = 3000)
        {
            if (wv2 == null || wv2.CoreWebView2 == null)
                return null;

            const string script =
                "(typeof tinymce !== 'undefined' && tinymce.activeEditor && tinymce.activeEditor.initialized) " +
                "? tinymce.activeEditor.getContent() : null;";

            try
            {
                Task<string> scriptTask = wv2.CoreWebView2.ExecuteScriptAsync(script);
                Task completed = await Task.WhenAny(scriptTask, Task.Delay(timeoutMs));
                if (completed != scriptTask)
                {
                    Logger.Instance.Error("TryGetTinyContentAsync timed out");
                    return null;
                }

                string raw = await scriptTask;
                if (string.IsNullOrEmpty(raw) || string.Equals(raw, "null", StringComparison.Ordinal))
                    return null;

                return JsonSerializer.Deserialize<string>(raw);
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("TryGetTinyContentAsync failed: " + ex.Message);
                return null;
            }
        }

        internal static async Task<string> GetTinyContent(WebView2 wv2, PkeeMail pkee)
        {
            string content = await TryGetTinyContentAsync(wv2);
            if (content != null)
                return content;
            return pkee?.html;
        }
    }
}

/* keep
async void PrintHeight()
{
    var height = await MyWV2.CoreWebView2.ExecuteScriptAsync("document.body.scrollHeight.toString();"); // fail
    var height2 = await MyWV2.CoreWebView2.ExecuteScriptAsync("document.documentElement.scrollHeight.toString();");    // success!
    var height3 = await MyWV2.CoreWebView2.ExecuteScriptAsync("window.innerHeight.toString();"); // worked, slightly larger

    Debug.WriteLine($"browser height {height}");
    Debug.WriteLine($"browser height {height2}");
    Debug.WriteLine($"browser height {height3}");
}
*/

/*
// TODO
// good try! mother tinymce does not resize, so getting the size doesn't help, unless we do it first (or have it saved) then add 50 or whatever
async void SizeEditBrowser()
{
    var doch = await MyWV2.CoreWebView2.ExecuteScriptAsync("document.documentElement.scrollHeight.toString();");    // success!
    var winh = await MyWV2.CoreWebView2.ExecuteScriptAsync("window.innerHeight.toString();"); // worked, slightly larger

    var height = 250;
    if (int.TryParse(doch.Replace("\"", string.Empty), out int a))
    {
        if (a > height)
            height = a;
    }
    if (int.TryParse(winh.Replace("\"", string.Empty), out int b))
    {
        if (b > height)
            height = b;
    }
    // this.Height = height;
}
*/
