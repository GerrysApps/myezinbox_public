using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using Microsoft.Web.WebView2.Core;

namespace HardMail
{
    public partial class BrowserWindow : Window
    {
        public BrowserWindow()
        {
            InitializeComponent();
        }

        public async Task InitializeAsync()
        {
            try
            {
                var myfolder = $"{Util.MyFolder()}/cache";
                var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: myfolder);
                await WebView.EnsureCoreWebView2Async(environment);

                // Wire up event handlers
                WebView.CoreWebView2.SourceChanged += CoreWebView2_SourceChanged;
                WebView.CoreWebView2.DocumentTitleChanged += CoreWebView2_DocumentTitleChanged;
                WebView.CoreWebView2.HistoryChanged += CoreWebView2_HistoryChanged;
                WebView.NavigationStarting += WebView_NavigationStarting;
                WebView.NavigationCompleted += WebView_NavigationCompleted;
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("Failed to initialize BrowserWindow WebView2: " + ex.Message);
                MessageBox.Show("Failed to initialize browser: " + ex.Message);
            }
        }

        public void NavigateTo(string url)
        {
            if (WebView.CoreWebView2 != null)
            {
                UrlTextBox.Text = url;
                WebView.CoreWebView2.Navigate(url);
            }
        }

        private void CoreWebView2_SourceChanged(object sender, CoreWebView2SourceChangedEventArgs e)
        {
            UrlTextBox.Text = WebView.Source?.ToString() ?? string.Empty;
        }

        private void CoreWebView2_DocumentTitleChanged(object sender, object e)
        {
            this.Title = WebView.CoreWebView2.DocumentTitle;
        }

        private void CoreWebView2_HistoryChanged(object sender, object e)
        {
            BackButton.IsEnabled = WebView.CanGoBack;
            ForwardButton.IsEnabled = WebView.CanGoForward;
        }

        private void WebView_NavigationStarting(object sender, CoreWebView2NavigationStartingEventArgs e)
        {
            LoadingProgressBar.Visibility = Visibility.Visible;
        }

        private void WebView_NavigationCompleted(object sender, CoreWebView2NavigationCompletedEventArgs e)
        {
            LoadingProgressBar.Visibility = Visibility.Collapsed;
            BackButton.IsEnabled = WebView.CanGoBack;
            ForwardButton.IsEnabled = WebView.CanGoForward;
        }

        private void BackButton_Click(object sender, RoutedEventArgs e)
        {
            if (WebView.CanGoBack)
            {
                WebView.GoBack();
            }
        }

        private void ForwardButton_Click(object sender, RoutedEventArgs e)
        {
            if (WebView.CanGoForward)
            {
                WebView.GoForward();
            }
        }

        private void RefreshButton_Click(object sender, RoutedEventArgs e)
        {
            WebView.Reload();
        }

        private void GoButton_Click(object sender, RoutedEventArgs e)
        {
            NavigateToAddress();
        }

        private void UrlTextBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                NavigateToAddress();
            }
        }

        private void UrlTextBox_GotFocus(object sender, RoutedEventArgs e)
        {
            UrlTextBox.SelectAll();
        }

        private void NavigateToAddress()
        {
            string address = UrlTextBox.Text.Trim();
            if (string.IsNullOrEmpty(address))
                return;

            // Format address if protocol is missing
            if (!address.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
                !address.StartsWith("https://", StringComparison.OrdinalIgnoreCase) &&
                !address.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
            {
                address = "https://" + address;
            }

            try
            {
                WebView.CoreWebView2.Navigate(address);
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("Navigation failed to: " + address + " - " + ex.Message);
            }
        }
    }
}
