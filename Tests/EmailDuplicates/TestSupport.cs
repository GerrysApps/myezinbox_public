// Isolate the production database classes from UI, registry, and real mail data.
namespace HardMail
{
    internal static class Reggy
    {
        internal static string Username() => "duplicate-regression";
    }

    internal static class Util
    {
        internal static string MyFolder() => Environment.CurrentDirectory;
        internal static long date2Unix(DateTime value) => new DateTimeOffset(value).ToUnixTimeSeconds();
        internal static DateTime unix2DateTime(int value) => DateTimeOffset.FromUnixTimeSeconds(value).LocalDateTime;
        internal static int GetInt(object value) => Convert.ToInt32(value);
        internal static bool GetBool(object value) => Convert.ToBoolean(value);
    }

    internal sealed class Logger
    {
        internal static Logger Instance { get; } = new();
        internal List<string> Errors { get; } = new();
        internal void Info(string value) { }
        internal void Error(string value) => Errors.Add(value);
    }

    internal sealed class PkeeMail
    {
        internal string uid, to, received_by, from, cc, subject, html, text, folder;
        internal bool read, ai, highlight;
        internal DateTime date;
        internal int rowid = -1;
        internal List<string> attachments = new();
    }
}
