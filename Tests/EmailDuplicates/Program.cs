using System.Data.SQLite;
using System.Diagnostics;
using System.IO;
using HardMail;

const string account = "reader@example.com";
const string otherAccount = "other@example.com";
var originalDirectory = Environment.CurrentDirectory;
var fixtureDirectory = args.Length == 2 ? args[1] : Path.Combine(Path.GetTempPath(), "email-duplicates-" + Guid.NewGuid());
Directory.CreateDirectory(fixtureDirectory);
Environment.CurrentDirectory = fixtureDirectory;

try
{
    if (args.Length == 2 && args[0] == "--check-persistence")
    {
        var reopened = new EmailsTable();
        Check(reopened.EmailExists("permanent." + account), "Deleted ID survives process restart");
        Check(!reopened.InsertReceivedEmail(Mail("permanent", account), EmailsTable.Inbox), "Restart cannot reinsert deleted mail");
        Check(Logger.Instance.Errors.Count == 0, string.Join(Environment.NewLine, Logger.Instance.Errors));
        return;
    }

    // Simulate an existing user's database before the new history table exists.
    using (var connection = new SQLiteConnection("Data Source=duplicate-regression.hardmail.s3db"))
    {
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = @"CREATE TABLE Emails (
            [from] VARCHAR NOT NULL, [to] VARCHAR NOT NULL, received_by VARCHAR, cc VARCHAR,
            [read] BOOLEAN DEFAULT 0, ai BOOLEAN DEFAULT 0, date INTEGER NOT NULL,
            subject VARCHAR, html VARCHAR, text VARCHAR, folder VARCHAR, attachments VARCHAR, uid VARCHAR);
            INSERT INTO Emails ([from], [to], received_by, date, folder, uid)
            VALUES ('sender@example.com', 'reader@example.com', 'reader@example.com', 1, 'Trash', 'legacy.reader@example.com')";
        command.ExecuteNonQuery();
    }

    var table = new EmailsTable();
    var permanent = Mail("permanent", account);
    Check(table.InsertReceivedEmail(permanent, EmailsTable.Inbox), "First download inserts");
    Check(permanent.rowid > 0 && permanent.rowid == RowId(permanent.uid), "Freshly downloaded object has its database row ID");
    Check(!table.InsertReceivedEmail(permanent, EmailsTable.Inbox), "Second download skips existing mail");
    // Reproduce the UI: delete the just-downloaded object without reloading it.
    table.Delete(permanent.rowid, EmailsTable.Inbox);
    Check(Folder(permanent.uid) == EmailsTable.Deleted, "Inbox delete moves to Trash");
    Check(table.GetNewEmails(account, null, EmailsTable.Inbox).Count == 0, "Refresh cannot resurrect a freshly deleted message");
    Check(!table.InsertReceivedEmail(permanent, EmailsTable.Inbox), "Trash still prevents a duplicate");
    table.Delete(RowId("legacy." + account), EmailsTable.Deleted);
    Check(table.EmailExists("legacy." + account), "Migration protects preexisting mail when deleted");
    table.Delete(permanent.rowid, EmailsTable.Deleted);
    Check(RowId(permanent.uid) == -1, "Permanent delete removes message content");
    Check(table.EmailExists(permanent.uid), "Permanent delete retains identity");
    Check(!table.InsertReceivedEmail(permanent, EmailsTable.Inbox), "Download after permanent deletion skips mail");

    var spam = Mail("spam", account);
    Check(table.InsertReceivedEmail(spam, EmailsTable.Spam), "Spam first download inserts");
    table.Delete(spam.rowid, EmailsTable.Spam);
    Check(!table.InsertReceivedEmail(spam, EmailsTable.Spam), "Deleted spam cannot return as spam");
    Check(!table.InsertReceivedEmail(spam, EmailsTable.Inbox), "Deleted spam cannot return in Inbox");

    foreach (var folder in new[] { EmailsTable.Deleted, EmailsTable.Spam, "Deleted" })
    {
        var old = Mail("startup-" + folder, account, DateTime.Now.AddDays(-31));
        Check(table.InsertReceivedEmail(old, folder), "Old message inserts for " + folder);
        table.DeleteOldDeleted();
        Check(RowId(old.uid) == -1, "Startup cleanup removes content for " + folder);
        Check(!table.InsertReceivedEmail(old, EmailsTable.Inbox), "Startup cleanup retains identity for " + folder);

        var purged = Mail("purge-" + folder, account, DateTime.Now.AddDays(-2));
        Check(table.InsertReceivedEmail(purged, folder), "Purge fixture inserts for " + folder);
        table.PurgeDeleted(Util.date2Unix(DateTime.Now));
        Check(RowId(purged.uid) == -1, "Bulk purge removes content for " + folder);
        Check(!table.InsertReceivedEmail(purged, EmailsTable.Inbox), "Bulk purge retains identity for " + folder);
    }

    var quoted = Mail("quote's-message", account);
    Check(table.InsertReceivedEmail(quoted, EmailsTable.Spam), "Quoted Message-ID inserts");
    table.Delete(RowId(quoted.uid), EmailsTable.Spam);
    Check(!table.InsertReceivedEmail(quoted, EmailsTable.Inbox), "Quoted Message-ID is still recognized after deletion");

    Check(table.InsertReceivedEmail(Mail("permanent", otherAccount), EmailsTable.Inbox), "Same Message-ID in another account inserts");
    var otherDeleted = Mail("other-deleted", otherAccount);
    Check(table.InsertReceivedEmail(otherDeleted, EmailsTable.Spam), "Other account spam inserts");
    table.Delete(RowId(otherDeleted.uid), EmailsTable.Spam);

    // Old versions could have more than one row with the same uid.
    table.Execute("INSERT INTO Emails ([from], [to], received_by, date, folder, uid) VALUES (@p0, @p1, @p1, 1, 'Inbox', @p2)",
        new object[] { "sender@example.com", account, "duplicate." + account });
    table.Execute("INSERT INTO Emails ([from], [to], received_by, date, folder, uid) VALUES (@p0, @p1, @p1, 1, 'Inbox', @p2)",
        new object[] { "sender@example.com", account, "duplicate." + account });
    Check(table.EmailExists("duplicate." + account), "Existing duplicate rows still count as downloaded");
    Check(!table.InsertReceivedEmail(Mail("duplicate", account), EmailsTable.Inbox), "Existing duplicates do not multiply");
    foreach (var row in table.Select("SELECT rowid FROM Emails WHERE uid = @p0", new object[] { "duplicate." + account }))
        table.Delete(Convert.ToInt32(row["rowid"]), EmailsTable.Inbox);
    Check(table.EmailExists("duplicate." + account), "Multiple copies in Trash are still recognized");
    Check(!table.InsertReceivedEmail(Mail("duplicate", account), EmailsTable.Inbox), "Moving duplicate copies to Trash cannot make them new again");

    var startInfo = new ProcessStartInfo("dotnet") { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false, CreateNoWindow = true };
    startInfo.ArgumentList.Add(typeof(EmailsTable).Assembly.Location);
    startInfo.ArgumentList.Add("--check-persistence");
    startInfo.ArgumentList.Add(fixtureDirectory);
    using (var child = Process.Start(startInfo))
    {
        var stdout = child.StandardOutput.ReadToEnd();
        var stderr = child.StandardError.ReadToEnd();
        child.WaitForExit();
        Check(child.ExitCode == 0, "History survives app restart: " + stdout + stderr);
    }

    table.DeleteAll(account);
    Check(!table.EmailExists(permanent.uid), "Account removal resets its history");
    Check(table.InsertReceivedEmail(permanent, EmailsTable.Inbox), "Re-added account may download mail again");
    Check(table.EmailExists(otherDeleted.uid), "Account removal preserves other accounts' history");
    Check(table.EmailExists("permanent." + otherAccount), "Account removal preserves other accounts' messages");
    Check(Logger.Instance.Errors.Count == 0, string.Join(Environment.NewLine, Logger.Instance.Errors));
    Console.WriteLine("PASS: deletion, migration, spam, cleanup, quoted IDs, existing duplicates, account isolation, and process restart.");

    int RowId(string uid)
    {
        var rows = table.Select("SELECT rowid FROM Emails WHERE uid = @p0 LIMIT 1", new object[] { uid });
        return rows.Count == 0 ? -1 : Convert.ToInt32(rows[0]["rowid"]);
    }

    string Folder(string uid) => (string)table.Select("SELECT folder FROM Emails WHERE uid = @p0", new object[] { uid })[0]["folder"];
}
finally
{
    Environment.CurrentDirectory = originalDirectory;
    // The legacy Select helper leaves readers for finalization; release their
    // native handles before removing this disposable Windows database fixture.
    GC.Collect();
    GC.WaitForPendingFinalizers();
    SQLiteConnection.ClearAllPools();
    if (args.Length == 0)
        Directory.Delete(fixtureDirectory, recursive: true);
}

static PkeeMail Mail(string messageId, string account, DateTime? date = null) => new()
{
    uid = messageId + "." + account, received_by = account, to = account,
    from = "sender@example.com", cc = "", subject = "Regression test",
    html = "<p>Test</p>", text = "Test", date = date ?? DateTime.Now
};

static void Check(bool condition, string description)
{
    if (!condition)
        throw new Exception("FAIL: " + description);
}
