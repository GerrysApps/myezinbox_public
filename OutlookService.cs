using System;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using Microsoft.Identity.Client;
using MailKit.Net.Imap;
using MailKit.Security;
using MimeKit;
using MailKit.Search;
using MailKit;
using System.Diagnostics;
// using MailKit;

namespace HardMail
{
    internal class OutlookService
    {
        // private static readonly object PortLock = new object(); // because of the callbacks can't run multiple accounts at the same time

        static private Object _lock = new object();
        static private bool _blocked = false;

        private static PublicClientApplicationOptions appoptions = new PublicClientApplicationOptions
        {
            TenantId = SomeConstants.consumers, // literally the text "consumers", no joke
            ClientName = SomeConstants.ClientName,
            ClientId = "fill-in-later", // SomeConstants.ClientId,
            RedirectUri = SomeConstants.OutlookCallback, // warning, single callback port, cannot validate across multiple accounts at the same time
        };

        private static string[] ImapScopes = {
           "email",
           "offline_access",
           "https://outlook.office.com/IMAP.AccessAsUser.All",
           "https://outlook.office.com/SMTP.Send",
        };

        private static string[] SmtpScopes = {
            "email",
            "offline_access",
            "https://outlook.office.com/SMTP.Send",
            "https://outlook.office.com/IMAP.AccessAsUser.All",
        };

        internal async Task<bool> ValidateAsync(string email)
        {
            try
            {
                return await ConnectAndDownloadEmails(email, download: false);
            }
            catch (Exception ex)
            {
                Logger.Instance.Error($"Validate() " + ex.Message);
                return false;
            }
        }

        internal void Download(string email)
        {
            try
            {
                ConnectAndDownloadEmails(email, download: true).Wait();
            }
            catch (Exception ex)
            {
                Logger.Instance.Error($"Download() " + ex.Message);
            }
        }

        private async Task<bool> ConnectAndDownloadEmails(string email, bool download)
        {
            try
            {
                using (var client = new ImapClient())
                {
                    client.Connect("outlook.office365.com", 993, SecureSocketOptions.Auto); // .SslOnConnect);
                    if (!client.AuthenticationMechanisms.Contains("OAUTHBEARER") &&
                        !client.AuthenticationMechanisms.Contains("XOAUTH2")) // always XOAUTH2 for me 
                    {
                        MainWindow.Instance.TitleMessageThreadSafe($"", tooltip: false, timestamp: false);
                        Logger.Instance.Error("client.AuthenticationMechanisms failed");
                        return false;
                    }

                    Debug.WriteLine($"{email} blocked? {_blocked} ");
                    for (var i = 0; i < 120 && _blocked; i++)
                    {
                        Debug.WriteLine($"{email} waiting for port to be free {i} seconds");
                        Thread.Sleep(1000);
                    }
                    if (_blocked)
                        return false;

                    bool authenticated = false;
                    try
                    {
                        lock (_lock) { _blocked = true; }
                        authenticated = await Task.Run(() => AuthenticateImapAsync(client, email));
                        lock (_lock) { _blocked = false; }
                    }
                    catch (Exception ex)
                    {
                        lock (_lock) { _blocked = false; }
                        Logger.Instance.Error("AuthenticateImapAsync() " + ex.Message);
                        MainWindow.Instance.TitleMessageThreadSafe($"{ex.Message}", tooltip: false, timestamp: false);
                        return false;
                    }
                    finally
                    {
                        lock (_lock) { _blocked = false; }
                    }
                    Debug.WriteLine($"{email} blocked: {_blocked} ");

                    if (!authenticated)
                        MainWindow.Instance.TitleMessageThreadSafe($"Failed to authenticate {email}", tooltip: true, timestamp: true);

                    if (authenticated && download)
                    {
                        MaleService.ProcessFolder(email, client.Inbox);
                        var spamFolder = client.GetFolder("Junk"); //  Spam");
                        MaleService.ProcessSpam(email, spamFolder);
                    }

                    client.Disconnect(quit: false);
                    return authenticated;
                }
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("client.AuthenticationMechanisms failed");
                MainWindow.Instance.TitleMessageThreadSafe($"{ex.Message}");
                return false;
            }
        }

        internal async void Delete(string email, string messageId)
        {
            using (var client = new ImapClient())
            {
                client.Connect("outlook.office365.com", 993, SecureSocketOptions.Auto); // .SslOnConnect);
                if (!client.AuthenticationMechanisms.Contains("OAUTHBEARER") &&
                    !client.AuthenticationMechanisms.Contains("XOAUTH2")) // always XOAUTH2 for me 
                {
                    return;
                }

                bool authenticated = await Task.Run(() => AuthenticateImapAsync(client, email));
                if (!authenticated)
                    return;

                client.Inbox.Open(FolderAccess.ReadWrite);
                var uids = client.Inbox.Search(SearchQuery.HeaderContains("Message-Id", messageId));
                if (uids == null || uids.Count == 0)
                    return;
                client.Inbox.AddFlags(uids, MessageFlags.Deleted, silent: true);
                client.Inbox.Expunge();
                Logger.Instance.Info($"delete message {messageId} off outlook server for {email}");

                client.Disconnect(quit: false);
            }
        }

        private static int GetPortForAccount(string email)
        {
            // Generate a unique port number based on the email hash or use a port pool
            int basePort = 8400;
            return basePort + (Math.Abs(email.GetHashCode()) % 100); // Use a range of 100 ports
        }

        private async Task<bool> AuthenticateImapAsync(ImapClient client, string email)
        {
            bool debug = false;
            var loglevel = debug ? LogLevel.Verbose : LogLevel.Error;

            // april 27
            appoptions.ClientId = await ClientIdProvider.GetClientIdAsync();
            appoptions.RedirectUri = $"http://localhost:{GetPortForAccount(email)}/"; // use a different port for each account

            var publicClientApplication = PublicClientApplicationBuilder
                .CreateWithApplicationOptions(appoptions)
                .WithLogging((level, message, containsPii) =>
                {
                    if (debug)
                        Logger.Instance.Info($"MSAL Log: {level} {message}");
                }, loglevel, enablePiiLogging: false, enableDefaultPlatformLogging: debug)
                .Build();

            TokenCacheHelper.SetEmail(Util.MyFolder(), "imap", email);
            TokenCacheHelper.EnableSerialization(publicClientApplication.UserTokenCache);

            AuthenticationResult result = null;
            bool silent;
            try
            {
                var accounts = await publicClientApplication.GetAccountsAsync();
                var account = accounts.FirstOrDefault(a =>
                    a.Username.Equals(email, StringComparison.OrdinalIgnoreCase));

                if (account != null)
                {
                    result = await publicClientApplication
                        .AcquireTokenSilent(ImapScopes, account)
                        .ExecuteAsync();
                }
                silent = true;
            }
            catch (MsalUiRequiredException)
            {
                silent = false;
                result = null;
            }

            try
            {
                if (result == null)
                {
                    // Add system browser options
                    var systemWebViewOptions = new SystemWebViewOptions
                    {
                        OpenBrowserAsync = async (uri) =>
                        {
                            await Task.Run(() => Process.Start(new ProcessStartInfo
                            {
                                FileName = uri.ToString(),
                                UseShellExecute = true
                            }));
                        }
                    };

                    result = await publicClientApplication
                        .AcquireTokenInteractive(ImapScopes)
                        .WithLoginHint(email)
                        .WithPrompt(Prompt.Consent)
                        .WithSystemWebViewOptions(systemWebViewOptions)
                        .ExecuteAsync();

                    silent = false;
                }
            }
            catch (Exception ex)
            {
                Logger.Instance.Error($"Interactive authentication failed: {ex.Message}");
                return false;
            }

            if (result?.Account?.Username == null ||
                !result.Account.Username.Trim().Equals(email.Trim(), StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            try
            {
                SaslMechanism oauth2 = client.AuthenticationMechanisms.Contains("OAUTHBEARER")
                    ? new SaslMechanismOAuthBearer(result.Account.Username, result.AccessToken)
                    : new SaslMechanismOAuth2(result.Account.Username, result.AccessToken);

                await client.AuthenticateAsync(oauth2);

                if (!silent)
                {
                    await Task.Delay(999); // Increased delay slightly, using Task.Delay instead of Thread.Sleep
                }
                return true;
            }
            catch (Exception e)
            {
                Logger.Instance.Error($"IMAP Authentication failed: {e.Message}");
                return false;
            }
        }

        private async Task<bool> AuthenticateImap_AwaiterAsync(ImapClient client, string email)
        {
            bool debug = false; // Util.InDebugMode();
            var loglevel = debug ? LogLevel.Verbose : LogLevel.Error;

            appoptions.ClientId = await ClientIdProvider.GetClientIdAsync();
            var publicClientApplication = PublicClientApplicationBuilder
                .CreateWithApplicationOptions(appoptions)
                .WithLogging((level, message, containsPii) =>
                {
                    if (debug)
                        Logger.Instance.Info($"MSAL Log: {level} {message}");
                }, loglevel, enablePiiLogging: false, enableDefaultPlatformLogging: debug)
                .Build();

            TokenCacheHelper.SetEmail(Util.MyFolder(), "imap", email);
            TokenCacheHelper.EnableSerialization(publicClientApplication.UserTokenCache);

            AuthenticationResult result = null;
            bool silent;
            try
            {
                var accounts = publicClientApplication.GetAccountsAsync().GetAwaiter().GetResult();
                var account = accounts.FirstOrDefault(a => a.Username.Equals(email, StringComparison.OrdinalIgnoreCase));

                // avoid unnecessary exceptions
                if (account != null)
                    result = publicClientApplication.AcquireTokenSilent(ImapScopes, account).ExecuteAsync().GetAwaiter().GetResult();
                silent = true;
            }
            catch (MsalUiRequiredException)
            {
                silent = false;
                result = null;
            }

            try
            {
                if (result == null)
                {


                    result = publicClientApplication.AcquireTokenInteractive(ImapScopes)
                        .WithLoginHint(email)
                        .WithPrompt(Prompt.Consent)
                        .ExecuteAsync().GetAwaiter().GetResult();
                    silent = false;
                }
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("not msaluirequiredexception " + ex.Message);
            }

            // being extra careful
            if (result == null || result.Account == null || result.Account.Username == null)
                return false;
            if (!result.Account.Username.Trim().ToLower().Equals(email.Trim().ToLower()))
                return false; // wrong email, abort

            try
            {
                SaslMechanism oauth2 = client.AuthenticationMechanisms.Contains("OAUTHBEARER") // do not use XOAUTH2
                    ? new SaslMechanismOAuthBearer(result.Account.Username, result.AccessToken)
                    : new SaslMechanismOAuth2(result.Account.Username, result.AccessToken);

                client.AuthenticateAsync(oauth2).GetAwaiter().GetResult();

                if (!silent)
                {
                    // this app may attempt auth with multiple accounts - which the callback port cannot handle
                    Thread.Sleep(666); // unsure how long it needs to reset before any attempt to use it again :-(
                }
                return true;
            }
            catch (Exception e)
            {
                Logger.Instance.Error("AuthenticateImap() well that didn't go so well " + e.Message);
            }
            return false;
        }

        internal void SendFeedback(string subject, string text, string from)
        {
            var pkee = new PkeeMail();
            pkee.from = from;
            pkee.to = "feedback@gerrysapps.com";
            pkee.subject = subject;
            pkee.text = text;
            pkee.html = text;
            SendEmail(pkee);
        }

        internal void SendEmail(PkeeMail pkee)
        {
            int step = 0;
            try
            {
                var token = _GetSmtpAccessTokenAsync(pkee.from); step++;
                var message = Pkee2Mime(pkee); step++;

                using (var client = new MailKit.Net.Smtp.SmtpClient())
                {
                    client.ConnectAsync("smtp.office365.com", 587, SecureSocketOptions.StartTls).GetAwaiter().GetResult(); step++;
                    client.AuthenticateAsync(new SaslMechanismOAuth2(pkee.from, token.Result)).GetAwaiter().GetResult(); step++;
                    Thread.Sleep(666); step++;
                    client.SendAsync(message).GetAwaiter().GetResult(); step++;
                    client.DisconnectAsync(true).GetAwaiter().GetResult(); step++;
                }
            }
            catch (Exception ex)
            {
                MainWindow.Instance.TitleMessageThreadSafe($"{ex.Message}", tooltip: false, timestamp: false);
                Logger.Instance.Error($"Outlook.SendEmail failed at step {step} with error {ex.Message}");
            }
        }

        // this async , it DOES NOT WORK
        /*
        private async Task<string> GetSmtpAccessTokenAsync(string email)
        {
            appoptions.ClientId = Util.Cid(); // TODO new Codec("cid").Decrypt(Util.Cid());
            var publicClientApplication = PublicClientApplicationBuilder
                .CreateWithApplicationOptions(appoptions)
                .Build();

            TokenCacheHelper.SetEmail(Util.MyFolder(), "smtp", email);
            TokenCacheHelper.EnableSerialization(publicClientApplication.UserTokenCache);

            AuthenticationResult result;
            try
            {
                var accounts = await publicClientApplication.GetAccountsAsync();
                var account = accounts.FirstOrDefault(a => a.Username.Equals(email, StringComparison.OrdinalIgnoreCase));
                result = account != null
                    ? await publicClientApplication.AcquireTokenSilent(SmtpScopes, account)
                        .ExecuteAsync()
                    : await publicClientApplication.AcquireTokenInteractive(SmtpScopes)
                        .WithLoginHint(email)
                        .WithPrompt(Prompt.Consent)
                        .ExecuteAsync();
            }
            catch (MsalUiRequiredException)
            {
                result = await publicClientApplication.AcquireTokenInteractive(SmtpScopes)
                    .WithLoginHint(email)
                    .WithPrompt(Prompt.Consent)
                    .ExecuteAsync();
            }

            return result.AccessToken;
        }
        */

        private async Task<string> _GetSmtpAccessTokenAsync(string email)
        {
            appoptions.ClientId = await ClientIdProvider.GetClientIdAsync();
            var publicClientApplication = PublicClientApplicationBuilder
                .CreateWithApplicationOptions(appoptions)
                .Build();

            TokenCacheHelper.SetEmail(Util.MyFolder(), "smtp", email);
            TokenCacheHelper.EnableSerialization(publicClientApplication.UserTokenCache);

            AuthenticationResult result;
            try
            {
                var accounts = publicClientApplication.GetAccountsAsync().GetAwaiter().GetResult();
                var account = accounts.FirstOrDefault(a => a.Username.Equals(email, StringComparison.OrdinalIgnoreCase));
                result = account != null
                    ? publicClientApplication.AcquireTokenSilent(SmtpScopes, account)
                        .ExecuteAsync().GetAwaiter().GetResult()
                    : publicClientApplication.AcquireTokenInteractive(SmtpScopes)
                        .WithLoginHint(email)
                        .WithPrompt(Prompt.Consent)
                        .ExecuteAsync().GetAwaiter().GetResult();
            }
            catch (MsalUiRequiredException)
            {
                result = publicClientApplication.AcquireTokenInteractive(SmtpScopes)
                    .WithLoginHint(email)
                    .WithPrompt(Prompt.Consent)
                    .ExecuteAsync().GetAwaiter().GetResult();
            }

            return result.AccessToken;
        }

        private MimeMessage Pkee2Mime(PkeeMail pkee)
        {
            var tokens = pkee.from.Split('@');

            string name = Reggy.GetStringValue($"{pkee.from}.name");

            var email = new MimeMessage();
            email.From.Add(new MailboxAddress(name, pkee.from));

            var tos = pkee.to.Split(',');
            foreach (var to in tos)
            {
                name = Reggy.GetStringValue($"{to}.name");
                email.To.Add(new MailboxAddress(name, to));
            }

            // TODO cc, bcc
            email.Subject = pkee.subject;
            var builder = new BodyBuilder();

            builder.TextBody = pkee.text;
            EmailUtil.SetHtmlBodyWithInlineImages(builder, pkee.html);

            foreach (var a in pkee.attachments)
                builder.Attachments.Add(a);

            email.Body = builder.ToMessageBody();

            return email;

        }

        internal static void RemoveTokens(string email)
        {
            var folder = Util.MyFolder();
            var cacheFilePath = $"{folder}/{email}.imap.token";
            if (File.Exists(cacheFilePath))
                File.Delete(cacheFilePath);
            cacheFilePath = $"{folder}/{email}.smtp.token";
            if (File.Exists(cacheFilePath))
                File.Delete(cacheFilePath);
        }

    } // end of class

    // tokens are supposed to be cached automatically(?) but not in my experience; Bing Copilot wrote this class
    internal static class TokenCacheHelper
    {
        private static string CacheFilePath;
        private static readonly object FileLock = new object();

        internal static void SetEmail(string folder, string scope, string email)
        {
            CacheFilePath = $"{folder}/{email}.{scope}.token";
        }

        internal static void Delete(string email)
        {
            var scope = "imap";
            CacheFilePath = $"{Util.MyFolder()}/{email}.{scope}.token";
            if (File.Exists(CacheFilePath))
                File.Delete(CacheFilePath);

            scope = "smtp";
            CacheFilePath = $"{Util.MyFolder()}/{email}.{scope}.token";
            if (File.Exists(CacheFilePath))
                File.Delete(CacheFilePath);
        }

        public static void EnableSerialization(ITokenCache tokenCache)
        {
            tokenCache.SetBeforeAccess(BeforeAccessNotification);
            tokenCache.SetAfterAccess(AfterAccessNotification);
        }

        private static void BeforeAccessNotification(TokenCacheNotificationArgs args)
        {
            lock (FileLock)
            {
                if (File.Exists(CacheFilePath))
                {
                    byte[] encryptedData = File.ReadAllBytes(CacheFilePath);
                    byte[] decryptedData = ProtectedData.Unprotect(encryptedData, null, DataProtectionScope.CurrentUser);
                    args.TokenCache.DeserializeMsalV3(decryptedData);
                }
            }
        }

        private static void AfterAccessNotification(TokenCacheNotificationArgs args)
        {
            if (args.HasStateChanged)
            {
                lock (FileLock)
                {
                    byte[] cachedData = args.TokenCache.SerializeMsalV3();
                    byte[] encryptedData = ProtectedData.Protect(cachedData, null, DataProtectionScope.CurrentUser);
                    File.WriteAllBytes(CacheFilePath, encryptedData);
                }
            }
        }
    }

}

/*
        internal async Task SendEmailAsync(PkeeMail pkee)
        {
            int step = 0;
            try
            {
                // MainWindow.Instance.TitleMessageThreadSafe($"Sending...", tooltip: false, timestamp: false);
                Logger.Instance.Info($"Get Token...");
                var token = await _GetSmtpAccessTokenAsync(pkee.from); step++;
                Logger.Instance.Info($"Create message...");
                var message = Pkee2Mime(pkee); step++;

                Logger.Instance.Info($"Connect...");
                using (var client = new MailKit.Net.Smtp.SmtpClient())
                {
                    step++;
                    Logger.Instance.Info($"Connect some more...");
                    await client.ConnectAsync("smtp.office365.com", 587, SecureSocketOptions.StartTls); step++;
                    Logger.Instance.Info($"Authenticate...");
                    await client.AuthenticateAsync(new SaslMechanismOAuth2(pkee.from, token)); step++;
                    Thread.Sleep(666);
                    Logger.Instance.Info($"Send...");
                    await client.SendAsync(message); step++;
                    Logger.Instance.Info($"Disconnect...");
                    await client.DisconnectAsync(true); step++;
                }
            }
            catch (Exception ex)
            {
                MainWindow.Instance.TitleMessageThreadSafe($"{ex.Message}", tooltip: false, timestamp: false);
                Logger.Instance.Error($"Outlook.SendEmail failed at step {step} with error {ex.Message}");
            }
        }

 */
