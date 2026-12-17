using System;
using System.IO;
using System.Text.Json;
using System.Diagnostics;
using System.Collections.Generic;
using MailKit;
using MimeKit;
using MailKit.Net.Imap;
using MailKit.Search;

#nullable disable // or <Nullable>disable</Nullable> to .proj file in the <PropertyGroup> section

// try this???
// https://www.codewrecks.com/post/security/accessing-office-365-imap-with-oauth2/


namespace HardMail
{
    internal class EmailServiceParams
    {
        public string suffix { get; set; } = string.Empty; // for example "gmail.com" 
        public string imap { get; set; } = string.Empty; // for example "imap.gmail.com"
        public int imap_port { get; set; } = 993;
        public string smtp { get; set; } = string.Empty; // for example "smtp.gmail.com" 
        public int smtp_port { get; set; } = 587; // 465 is fallback
        public string spam { get; set; } = "Spam"; // Spam, Bulk, Junk

        public EmailServiceParams(string suffix, string imap, int imap_port, string smtp, int smtp_port = 587, string spam = "Spam")
        {
            this.suffix = suffix;
            this.imap = imap;
            this.imap_port = imap_port;
            this.smtp = smtp;
            this.smtp_port = smtp_port;
            this.spam = spam;
        }
    }

    // manages all the known possible connections parameters
    // authorizes, reads and sends
    // TODO POP3 isn't done
    internal class MaleService
    {
        private const string ProvidersFile = "EmailServices.v2.json";

        // hint: try 587 before 465 when guessing the correct port
        private static List<EmailServiceParams> _providers = new List<EmailServiceParams>
        {
            new EmailServiceParams("gmail.com",    "imap.gmail.com",      993, "smtp.gmail.com",      spam:"[Gmail]/Spam"),
            new EmailServiceParams("aol.com",      "imap.aol.com",        993, "smtp.aol.com",        spam: "Bulk"), // it is called Spam but throws exception
            new EmailServiceParams("yahoo.com",    "imap.mail.yahoo.com", 993, "smtp.mail.yahoo.com", spam:"Bulk"), // 465 or 587, 587 works for me
            new EmailServiceParams("zoho.com",     "imap.zoho.com",       993, "smtp.zoho.com"), // 465 with SSL or 587 with TLS1
            new EmailServiceParams("zohocloud.ca", "imap.zohocloud.ca",   993, "smtp.zohocloud.ca", 465), // 465 with SSL or 587 with TLS1
            new EmailServiceParams("smtp-brevo.com", "",                    0, "smtp-relay.brevo.com", 587), // 465 with SSL or 587 with TLS1
            new EmailServiceParams("owlai.cc",     "mail.privateemail.com",       993, "mail.privateemail.com", 465),
        };

        internal static void Initialize()
        {
            LoadProvidersFromDisk();
        }

        static void SaveProvidersToDisk(EmailServiceParams esp = null)
        {
            if (esp != null)
                _providers.Add(esp);
            string jsonString = JsonSerializer.Serialize(_providers, new JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(ProvidersFile, jsonString);
        }

        static void LoadProvidersFromDisk()
        {
            if (File.Exists(ProvidersFile))
            {
                string jsonString = File.ReadAllText(ProvidersFile);
                _providers = JsonSerializer.Deserialize<List<EmailServiceParams>>(jsonString);
            }
            else
            {
                SaveProvidersToDisk();
            }
        }

        internal static bool KnownServer(string email)
        {
            return Server(email) != null;
        }

        internal static EmailServiceParams Server(string email)
        {
            if (email == null || email.IndexOf("@") == -1)
                return null;
            var tokens = email.Split('@');
            return _providers.Find(thing => thing.suffix == tokens[1]);
        }

        // imap/smtp values are for unknown providers that are not in our list yet
        internal static bool Validate(string email, string password, string imap, int imap_port, string smtp, int smtp_port)
        {
            bool unknownprovider = false;
            email = email.ToLower();

            var esp = Server(email);
            if (esp == null)
            {
                if (imap_port == 0)
                    return false;
                esp = new EmailServiceParams(email.Split('@')[1], imap, imap_port, smtp, smtp_port);
                unknownprovider = true;
            }

            try
            {
                using (var client = new ImapClient())
                {
                    client.Connect(esp.imap, esp.imap_port, MailKit.Security.SecureSocketOptions.SslOnConnect);


                    client.Authenticate(email, password);
                    client.Inbox.Open(FolderAccess.ReadOnly);

                    Reggy.SetValue($"{email}.imap", $"{esp.imap},{esp.imap_port}");

                    client.Disconnect(true);
                    client.Dispose();

                    if (unknownprovider)
                        SaveProvidersToDisk(esp);
                    unknownprovider = false;

                    return true;
                }
            }
            catch (MailKit.Security.AuthenticationException mex)
            {
                Logger.Instance.Error($"Failed to connect to {esp.imap}.{esp.imap_port} for email {email}");
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("Validate() " + ex.ToString());
            }
            return false;
        }

        internal static bool OutlookEmail(string email)
        {
            return (email.ToLower().IndexOf("outlook.com") > 0 || email.ToLower().IndexOf("live.com") > 0 || email.ToLower().IndexOf("hotmail.com") > 0);
        }

        // TODO change to non-static
        internal static void ReadEmails(string email, string password)
        {
            Logger.Instance.Info($"incomig read emails {email}");

            if (OutlookEmail(email))
            {
                new OutlookService().Download(email);
                return;
            }

            bool brevo = email.ToLower().IndexOf("smtp-brevo.com") >= 0;
            if (brevo)
                return;

            var esp = Server(email);
            if (esp == null)
                return;

            var imap_ok = Reggy.GetStringValue($"{email}.imap");
            Logger.Instance.Info($"imap {email} {imap_ok}");

            if (!string.IsNullOrEmpty(imap_ok))
            {
                var tokens = imap_ok.Split(',');
                Logger.Instance.Info($"{email} tokens[1] {tokens[1]}");
                esp.imap = tokens[0];
                esp.imap_port = Util.GetInt(tokens[1], esp.imap_port);
            }

            using (var client = new ImapClient())
            {
                try
                {
                    Logger.Instance.Info($"connect {email} {esp.imap}");
                    client.Connect(esp.imap, esp.imap_port, true);
                    Logger.Instance.Info($"connected, auth {email} {esp.imap}");
                    client.Authenticate(email, password);
                    Logger.Instance.Info($"authenticated {email} {esp.imap}");
                }
                catch (MailKit.Security.AuthenticationException mex)
                {
                    Logger.Instance.Error($"{email} {esp.imap} {mex.Message}");
                    MainWindow.Instance.Warn($"Failed to authorize {email}, cannot access email server", mex.Message);
                    return;
                }
                catch (Exception ex)
                {
                    Logger.Instance.Error($"{email} {ex.Message}");
                    MainWindow.Instance.Warn($"Error attempting to access email server for {email}", ex.Message);
                    return;
                }

                try
                {
                    Logger.Instance.Info($"process folder {email}...");
                    ProcessFolder(email, client.Inbox);
                    Logger.Instance.Info($"process folder for {email} done");
                }
                catch (Exception ex)
                {
                    Logger.Instance.Error($"{email} process folder: " + ex.Message);
                    MainWindow.Instance.Warn($"Error attempting to read {email}", ex.Message);
                }

                try
                {
                    var spamFolder = client.GetFolder(esp.spam);
                    ProcessSpam(email, spamFolder);
                }
                catch (Exception ex)
                {
                    Logger.Instance.Error($"{email} does not have spam folder {esp.spam} {ex.Message}");
                }

                client.Disconnect(true);
                Logger.Instance.Info($"{email} disconnected (finished reading)");
            }
        }

        internal static void ProcessFolder(string email, IMailFolder folder, bool authonly = false)
        {
            folder.Open(FolderAccess.ReadOnly);

            IList<UniqueId> results = QueryIds(folder, email);

            var emailsTable = new EmailsTable();
            var count = 0;
            foreach (var uniqueId in results)
            {
                var message = folder.GetMessage(uniqueId);

                // Build uid early to check for duplicates before heavy processing
                string uid = message.MessageId;
                if (string.IsNullOrEmpty(uid))
                    uid = uniqueId.ToString();
                uid += $".{email}";

                if (!authonly && emailsTable.EmailExists(uid))
                {
                    Logger.Instance.Info($"{email} skipping already-downloaded email: {message.Subject}");
                    continue;
                }

                var attachments = SaveAttachments(message);

                Logger.Instance.Info($"{email} got email {message.Subject} {message.From}");
                if (!authonly)
                {
                    PkeeMail pk = PkeeMail.Translate(email, message, attachments);
                    pk.uid = uid;
                    MainWindow.Instance.YouGotMail(pk);
                    count++;
                }
            }

            Logger.Instance.Info($"New email count for {email}: {count}"); // TODO add to total somehow
        }

        internal static void ProcessSpam(string email, IMailFolder folder) // , EventHandler gotEmailHandler) // what is the point of an event handler anyway? I could just call MainWindow.Instance
        {
            folder.Open(FolderAccess.ReadOnly);

            IList<UniqueId> results = QueryIds(folder, $"{email}.spam");

            var emailsTable = new EmailsTable();
            foreach (var uniqueId in results)
            {
                var message = folder.GetMessage(uniqueId);

                // Build uid early to check for duplicates before heavy processing
                string uid = message.MessageId;
                if (string.IsNullOrEmpty(uid))
                    uid = uniqueId.ToString();
                uid += $".{email}";

                if (emailsTable.EmailExists(uid))
                    continue;

                Debug.WriteLine($"got some spam {message.Subject} {message.From}"); // TODO process june 15
                var pk = PkeeMail.Translate(email, message, new List<String>(), true);
                pk.uid = uid;
                EmailProcessor.YouGotSpam(pk);
            }
        }

        private static IList<UniqueId> QueryIds(IMailFolder folder, string emailkey)
        {
            var lastCheckUnix = Reggy.LastRead(emailkey); // assume this returns a Unix timestamp string or null

            // Always work in UTC
            DateTime cutoff;

            if (lastCheckUnix != null && long.TryParse(lastCheckUnix.ToString(), out long unixTime))
            {
                // Convert Unix time to UTC DateTime (properly)
                cutoff = DateTimeOffset.FromUnixTimeSeconds(unixTime).UtcDateTime;
            }
            else
            {
                // Fallback: 10 days ago in UTC
                cutoff = DateTime.UtcNow.AddDays(-10);
            }

            // Update last check time *before* searching (to avoid race conditions)
            Reggy.UpdateRead(emailkey, DateTime.UtcNow);

            // IMAP SINCE has day resolution, so previously downloaded messages
            // may be returned again. EmailExists also remembers permanent deletions.
            var query = SearchQuery.DeliveredAfter(cutoff);
            return folder.Search(query);
        }

        private static IList<UniqueId> QueryIdsold(IMailFolder folder, string emailkey)
        {
            IList<UniqueId> results;
            var lastCheckTimestamp = Reggy.LastRead(emailkey);
            Reggy.UpdateRead(emailkey, DateTime.UtcNow);

            if (lastCheckTimestamp != null)
            {
                var dto = DateTimeOffset.FromUnixTimeSeconds(long.Parse(lastCheckTimestamp.ToString()));
                var query = SearchQuery.DeliveredAfter(dto.DateTime);
                results = folder.Search(query);
            }
            else
            {
                var fromDate = DateTime.Now.AddDays(-10);
                var query = SearchQuery.DeliveredAfter(fromDate);
                results = folder.Search(query);
            }
            return results;
        }

        internal static bool SendEmail(PkeeMail mail)
        {
            try
            {
                string password = PassMan.Get(mail.from);
                if (string.IsNullOrEmpty(mail.to))
                    return false; // TODO don't close compose
                return SendMail(mail, password);
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("send email async " + ex.Message); // TODO need to warn user
            }
            return false;

        }

        internal static bool ValidateBrevo(string address, string password)
        {
            try
            {
                using (var client = new MailKit.Net.Smtp.SmtpClient())
                {
                    client.ServerCertificateValidationCallback = (s, c, h, e) => true;
                    client.Connect("smtp-relay.brevo.com", 587, MailKit.Security.SecureSocketOptions.Auto);

                    client.Authenticate(address, password);

                    client.Disconnect(true);
                    return true;
                }
            }
            catch (Exception ex)
            {
                return false;
            }
        }

        private static bool SendMail(PkeeMail pkee, string password)
        {

            if (pkee.from.ToLower().IndexOf("outlook.com") > 0 || pkee.from.ToLower().IndexOf("live.com") > 0 || pkee.from.ToLower().IndexOf("hotmail.com") > 0)
            {
                new OutlookService().SendEmail(pkee);
                return true;
            }

            var tokens = pkee.from.Split('@');

            var provider = _providers.Find(thing => thing.suffix == tokens[1]);
            if (provider == null)
            {
                MainWindow.Instance.Warn($"Failed to find SMTP settings for {pkee.from}, cannot access email server");
                return false;
            }

            string name = Reggy.GetStringValue($"{pkee.from}.name");
            using (var client = new MailKit.Net.Smtp.SmtpClient())
            {
                client.ServerCertificateValidationCallback = (s, c, h, e) => true;
                client.Connect(provider.smtp, provider.smtp_port, MailKit.Security.SecureSocketOptions.Auto);

                client.Authenticate(pkee.from, password);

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
                // builder.HtmlBody = pkee.html != null && pkee.html.Length > 0 ? pkee.html : pkee.text;
                EmailUtil.SetHtmlBodyWithInlineImages(builder, pkee.html);

                // Add the attachment to the email
                foreach (var a in pkee.attachments)
                    builder.Attachments.Add(a);

                email.Body = builder.ToMessageBody();

                client.Send(email);
                client.Disconnect(true);
                return true;
            }
        }

        internal static void DeleteMessage(string email, string messageId)
        {
            try
            {
                var tokens = messageId.Split($".{email}"); // dot.email was added to make uuid's extra unique, remove
                if (tokens.Length == 1)
                {
                    Logger.Instance.Error($"failed to delete message {messageId}");
                    return;
                }
                if (OutlookEmail(email))
                {
                    new OutlookService().Delete(email, tokens[0]);
                    return;
                }

                var esp = Server(email);
                using (var client = new ImapClient())
                {
                    try
                    {
                        var password = PassMan.Get(email);
                        Logger.Instance.Info($"delete message {tokens[0]} off server {esp.imap} for {email}");
                        client.Connect(esp.imap, esp.imap_port, true);
                        client.Authenticate(email, password);
                        client.Inbox.Open(FolderAccess.ReadWrite);
                        var uids = client.Inbox.Search(SearchQuery.HeaderContains("Message-Id", tokens[0]));
                        client.Inbox.AddFlags(uids, MessageFlags.Deleted, silent: true);
                        client.Inbox.Expunge();
                        client.Disconnect(true);
                    }
                    catch (Exception ex)
                    {
                        Logger.Instance.Error("delete failed " + ex.Message + " " + email + " " + esp.imap);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.Instance.Error($"Delete message for {email} failed {ex.Message}");
            }
        }

        private static List<string> SaveAttachments(MimeMessage message)
        {
            var list = new List<string>();
            foreach (var attachment in message.Attachments)
            {
                if (attachment is MessagePart)
                {
                    try
                    {
                        var fileName = attachment.ContentDisposition?.FileName;
                        var path = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", fileName);
                        var rfc822 = (MessagePart)attachment;
                        if (string.IsNullOrEmpty(fileName))
                            path = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "attached-message.eml"); // TODO wtf is this?
                        using (var stream = File.Create(path))
                            rfc822.Message.WriteTo(stream);
                        list.Add(fileName);
                    }
                    catch (Exception ex)
                    {
                        Logger.Instance.Error("failed with attachment " + ex.ToString());
                    }
                }
                else
                {
                    try
                    {
                        var part = (MimePart)attachment;
                        var fileName = part.FileName;
                        var path = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", fileName);
                        using (var stream = File.Create(path))
                            part.Content.DecodeTo(stream);
                        list.Add(fileName);
                    }
                    catch (Exception ex)
                    {
                        Logger.Instance.Error("failed with attachment " + ex.ToString());
                    }
                }
            }
            return list;
        }

        internal static bool SendFeedback(string subject, string text, string from, string password)
        {
            if (OutlookEmail(from))
            {
                new OutlookService().SendFeedback(subject, text, from);
                return true;
            }

            string name = Reggy.GetStringValue($"{from}.name");

            var tokens = from.Split('@');
            var provider = _providers.Find(thing => thing.suffix == tokens[1]);

            using (var client = new MailKit.Net.Smtp.SmtpClient())
            {
                client.ServerCertificateValidationCallback = (s, c, h, e) => true;
                client.Connect(provider.smtp, provider.smtp_port, MailKit.Security.SecureSocketOptions.Auto);

                client.Authenticate(from, password);

                var email = new MimeMessage();
                email.From.Add(new MailboxAddress(name, from));

                email.To.Add(new MailboxAddress(name, "myezinbox.feedback@gerrysapps.com"));
                email.Subject = subject;

                var builder = new BodyBuilder();

                builder.TextBody = text;
                email.Body = builder.ToMessageBody();

                client.Send(email);
                client.Disconnect(true);
            }
            return true;
        }
    }
}
