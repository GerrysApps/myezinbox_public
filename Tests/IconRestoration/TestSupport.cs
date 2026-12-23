using System.Windows.Input;

namespace HardMail
{
    public class Kitty
    {
        internal string name = "Test";
        internal string email = "test@example.test";
    }

    public static class Reggy
    {
        internal static List<Kitty> Kitties() => new() { new Kitty() };
        internal static string GetStringValue(string name) => name == "labels" ? "Personal,Work" : "";
        internal static bool GetBoolValue(string name, bool fallback) => fallback;
        internal static double GetDoubleValue(string name) => 0;
        internal static void SetValue(string name, object value) => throw new InvalidOperationException("Unexpected settings write");
    }

    public class MainWindow
    {
        internal static readonly MainWindow Instance = new();
        internal double ActualWidth => 1400;
        internal void EmailChanged(EmailAddrezz value) { }
        internal void MailboxChanged(Mailbox value) { }
        internal void MainWindowKeyDown(object sender, KeyEventArgs args) { }
        internal void OpenUri(Uri uri) => throw new InvalidOperationException("Unexpected navigation");
    }

    public class PkeeMail
    {
        internal string subject = "Example message";
        internal string from = "sender@example.test";
        internal string to = "test@example.test";
        internal string cc = "";
        internal string received_by = "test@example.test";
        internal string folder = "Inbox";
        internal string text = new('a', 512);
        internal DateTime date = new(2026, 11, 27, 13, 0, 0);
        internal List<string> attachments = new();
        internal bool highlight;
        internal bool sent = false;
        internal bool read = true;
        internal bool ai = false;
        internal int rowid = 1;
    }

    internal class EmailsTable
    {
        internal const string Inbox = "Inbox", Sent = "Sent", Drafts = "Drafts", Spam = "Spam", Deleted = "Trash";
        internal void MarkRead(int rowid) { }
        internal void UpdateHighlight(PkeeMail mail) { }
        internal void UpdateFolder(PkeeMail mail, string folder) => mail.folder = folder;
    }

    internal static class Util
    {
        internal static bool InDebugMode() => false;
        internal static void getNameEmail(string value, out string address, out string name) => (address, name) = (value, "");
    }

    internal static class EmailUtil
    {
        internal static string Strip(string value) => value;
        internal static object FixEmail(string value) => value;
        internal static List<string> SplitAddressEntries(string value, bool mergeUnquotedNames = false) =>
            string.IsNullOrWhiteSpace(value)
                ? new List<string>()
                : new List<string>(value.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
    }

    internal static class HATHelper
    {
        internal static string buildTooltip(string value) => value;
    }

    internal static class MaleService
    {
        internal record ServerDetails(string imap, int imap_port, string smtp, int smtp_port);
        internal static ServerDetails Server(string address) => null;
    }
}
