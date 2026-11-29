using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using Microsoft.Identity.Client;
using Microsoft.Identity.Client.Extensibility;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;

public class WebView2CustomBrowser : ICustomWebUi
{
    public async Task<Uri> AcquireAuthorizationCodeAsync(Uri authorizationUri, Uri redirectUri, CancellationToken cancellationToken)
    {
        var tcs = new TaskCompletionSource<Uri>();

        // Create a new Window to host the WebView2 control
        var window = new Window
        {
            Width = 800,
            Height = 600,
            Title = "Sign in",
            WindowStartupLocation = WindowStartupLocation.CenterScreen
        };

        var webView = new WebView2
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch
        };

        window.Content = webView;

        // Initialize WebView2
        await webView.EnsureCoreWebView2Async();

        // Navigate to the authorization URI
        webView.CoreWebView2.Navigate(authorizationUri.ToString());

        // Handle navigation events
        webView.CoreWebView2.NavigationCompleted += (sender, args) =>
        {
            if (args.IsSuccess && webView.Source.ToString().StartsWith(redirectUri.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                // Extract the authorization code from the redirect URI
                tcs.TrySetResult(new Uri(webView.Source.ToString()));
                window.Close();
            }
        };

        // Handle window closing
        window.Closed += (sender, args) =>
        {
            if (!tcs.Task.IsCompleted)
            {
                tcs.TrySetCanceled();
            }
        };

        // Show the window
        window.ShowDialog();

        return await tcs.Task;
    }
}