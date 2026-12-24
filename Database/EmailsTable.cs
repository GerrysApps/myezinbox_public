using System;
using System.IO;
using System.Collections;
using System.Collections.Generic;
using System.Data.SQLite;
using System.Windows.Controls.Ribbon;
using System.Diagnostics;

namespace HardMail
{
    internal class EmailsTable : SqliteTable
    {
        public static string _copyright = "Copyright (c) 2023 - 2025 GerrysApps.com All rights reserved";

        internal const string Inbox = "Inbox";
        internal const string Sent = "Sent";
        internal const string Drafts = "Drafts";
        internal const string Spam = "Spam";
        internal const string Deleted = "Trash";

        // `from` is reserved, need to quote, same for `to`
        // ignore bcc for now
        string CREATEEMAIL = "CREATE TABLE [Emails] (" +
                        " [from] VARCHAR NOT NULL," +
                        " [to] VARCHAR NOT NULL," +
                        " [received_by] VARCHAR," +
                        " [cc] VARCHAR," +
                        " [read] BOOLEAN Default 0," +
                        " [ai] BOOLEAN Default 0," +
                        " [date] INTEGER NOT NULL," +
                        " [subject] VARCHAR," +
                        " [html] VARCHAR," +
                        " [text] VARCHAR," +
                        " [folder] VARCHAR," +
                        " [attachments] VARCHAR," +
                        " [uid] VARCHAR)";


        private static bool _done = false;
        internal EmailsTable() : base()
        {
            if (!_done)
            {
                CreateTable("Emails", CREATEEMAIL);
                EnsureColumnsExists();
                CreateIndexes();
                CreateDeletedEmailHistory();
                MigrateLegacyDeletedFolder();
                // MigrateSentEmails(); // june 15
            }
            _done = true;
        }

        private void CreateIndexes()
        {
            base.Execute("CREATE INDEX If Not Exists idx_date ON Emails (date)");
            base.Execute("CREATE INDEX If Not Exists idx_received_by ON Emails (received_by)");
            base.Execute("CREATE INDEX If Not Exists idx_folder ON Emails (folder)");
        }

        private void EnsureColumnsExists()
        {
            bool foundai = false;
            bool foundfolder = false;
            bool foundhighlight = false;
            try
            {
                if (database_ == null)
                    _Open();
                string checkColumn = @"PRAGMA table_info(Emails);";
                using (var command = new SQLiteCommand(checkColumn, database_))
                {
                    using (var reader = command.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            if (reader["name"].ToString() == "ai") foundai = true;
                            if (reader["name"].ToString() == "folder") foundfolder = true;
                            if (reader["name"].ToString() == "highlight") foundhighlight = true;
                        }
                    }
                }

                if (!foundai)
                    using (var command = new SQLiteCommand("ALTER TABLE Emails ADD COLUMN ai BOOLEAN Default 0;", database_))
                        command.ExecuteNonQuery();

                if (!foundfolder)
                    using (var command = new SQLiteCommand("ALTER TABLE Emails ADD COLUMN folder VARCHAR;", database_))
                        command.ExecuteNonQuery();
                if (!foundhighlight)
                    using (var command = new SQLiteCommand("ALTER TABLE Emails ADD COLUMN highlight BOOLEAN Default 0;", database_))
                        command.ExecuteNonQuery();


                _Close();
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("Failed to update database with new columns " + ex.Message);
            }
        }

        private static readonly object _emailLock = new();

        private void CreateDeletedEmailHistory()
        {
            // Keep only identity, not message content, after permanent deletion.
            // The trigger covers manual deletion and every bulk cleanup atomically.
            Execute(@"CREATE TABLE IF NOT EXISTS DeletedEmailHistory (
                uid TEXT NOT NULL PRIMARY KEY,
                received_by TEXT NOT NULL)");
            Execute(@"CREATE TRIGGER IF NOT EXISTS RememberDeletedEmail
                BEFORE DELETE ON Emails
                WHEN OLD.uid IS NOT NULL AND OLD.uid <> ''
                    AND OLD.received_by IS NOT NULL AND OLD.received_by <> ''
                BEGIN
                    INSERT OR IGNORE INTO DeletedEmailHistory (uid, received_by)
                    VALUES (OLD.uid, OLD.received_by);
                END");
        }

        private void MigrateLegacyDeletedFolder()
        {
            Execute("Update Emails Set folder = @p0 Where folder = 'Deleted'", new object[] { Deleted });
        }

        internal bool EmailExists(string uid)
        {
            const string sql = @"SELECT uid FROM Emails WHERE uid = @p0
                UNION ALL
                SELECT uid FROM DeletedEmailHistory WHERE uid = @p0
                LIMIT 1";
            return Select(sql, new object[] { uid }).Count != 0;
        }

        internal bool InsertReceivedEmail(PkeeMail pk, string folder)
        {
            long time_t = Util.date2Unix(pk.date);
            lock (_emailLock)
            {
                // Recheck inside the lock: another downloader may have inserted it
                // since MaleService's check, or it may have been deleted locally.
                if (EmailExists(pk.uid))
                    return false;

                string attaches = string.Empty;
                for (int i = 0; i < pk.attachments.Count; i++)
                {
                    if (attaches.Length > 0)
                        attaches += ",";
                    attaches += $"{pk.attachments[i]}";
                }

                string sql = "Insert Into Emails (uid,  `to`,     received_by,  `from`, cc,   read, date,   subject,    html,   text,     folder, attachments)" +
                      " Values            (@p0,   @p1,     @p2,           @p3,   @p4,  @p5,  @p6,    @p7,        @p8,    @p9,      @p10,   @p11)";

                object[] values = { pk.uid, pk.to, pk.received_by, pk.from, pk.cc, 0, time_t, pk.subject, pk.html, pk.text, folder, attaches };
                try
                {
                    if (!_Open())
                        return false;
                    using var command = new SQLiteCommand(sql, database_);
                    for (int i = 0; i < values.Length; i++)
                        command.Parameters.Add(new SQLiteParameter("@p" + i) { Value = values[i] });
                    if (command.ExecuteNonQuery() != 1)
                        return false;

                    // The UI uses this object immediately, including for deletion.
                    // Get the ID on the same connection that performed the insert.
                    pk.rowid = checked((int)database_.LastInsertRowId);
                    pk.folder = folder;
                    return true;
                }
                catch (Exception ex)
                {
                    Logger.Instance.Error("Failed to insert received email " + ex.Message);
                    return false;
                }
                finally
                {
                    _Close();
                }
            }
        }

        // TODO fix the hash function with new column name

        private static string FormatAttachments(List<string> attachments, bool filenameOnly)
        {
            if (attachments == null || attachments.Count == 0)
                return string.Empty;

            var entries = new List<string>(attachments.Count);
            for (int i = 0; i < attachments.Count; i++)
            {
                if (string.IsNullOrEmpty(attachments[i]))
                    continue;
                entries.Add(filenameOnly ? Path.GetFileName(attachments[i]) : attachments[i]);
            }
            return string.Join(",", entries);
        }

        // Inserts a new outgoing email or updates an existing draft row in place.
        // When draft is false and pk.rowid points to an existing Drafts row, promotes that row to Sent.
        internal bool InsertOutgoing(PkeeMail pk, bool draft = false)
        {
            if (pk == null)
                return false;

            long time_t = Util.date2Unix(pk.date);
            string attachments = FormatAttachments(pk.attachments, filenameOnly: !draft);
            string folder = draft ? Drafts : Sent;
            string from = pk.from ?? string.Empty;
            string to = pk.to ?? string.Empty;
            string cc = pk.cc ?? string.Empty;
            string subject = pk.subject ?? string.Empty;
            string html = pk.html ?? string.Empty;
            string text = pk.text ?? string.Empty;
            string uid = string.IsNullOrEmpty(pk.uid)
                ? $"{from}.{time_t}.{Guid.NewGuid().ToString("N").Substring(0, 8)}"
                : pk.uid;

            lock (_emailLock)
            {
                try
                {
                    if (!_Open())
                        return false;

                    if (pk.rowid > 0)
                    {
                        const string updateSql = @"Update Emails
                            Set `to` = @p0, `from` = @p1, cc = @p2, date = @p3,
                                subject = @p4, html = @p5, text = @p6, folder = @p7,
                                attachments = @p8, uid = @p9
                            Where rowid = @p10 And folder = @p11";
                        object[] updateValues = { to, from, cc, time_t, subject, html, text, folder, attachments, uid, pk.rowid, Drafts };
                        using var updateCmd = new SQLiteCommand(updateSql, database_);
                        for (int i = 0; i < updateValues.Length; i++)
                            updateCmd.Parameters.Add(new SQLiteParameter("@p" + i) { Value = updateValues[i] });

                        if (updateCmd.ExecuteNonQuery() == 1)
                        {
                            pk.uid = uid;
                            pk.folder = folder;
                            return true;
                        }
                    }

                    const string insertSql = "Insert Into Emails (uid, `to`,  received_by, `from`,   cc,    read, date,   subject,    html,    text,    folder, attachments)" +
                                             " Values             (@p0, @p1,   @p2,          @p3,     @p4,   @p5,  @p6,    @p7,        @p8,     @p9,     @p10,   @p11)";
                    object[] insertValues = { uid, to, string.Empty, from, cc, 1, time_t, subject, html, text, folder, attachments };
                    using var insertCmd = new SQLiteCommand(insertSql, database_);
                    for (int i = 0; i < insertValues.Length; i++)
                        insertCmd.Parameters.Add(new SQLiteParameter("@p" + i) { Value = insertValues[i] });

                    if (insertCmd.ExecuteNonQuery() != 1)
                        return false;

                    pk.rowid = checked((int)database_.LastInsertRowId);
                    pk.uid = uid;
                    pk.folder = folder;
                    return true;
                }
                catch (Exception ex)
                {
                    Logger.Instance.Error("Failed to save outgoing email " + ex.Message);
                    return false;
                }
                finally
                {
                    _Close();
                }
            }
        }

        internal void MarkAIed(int id)
        {
            string sql = "Update Emails Set ai = 1 Where rowid = @p0";
            Execute(sql, new object[] { id });
        }

        internal void MarkRead(int id)
        {
            string sql = "Update Emails Set read = 1 Where rowid = @p0";
            Execute(sql, new object[] { id });
        }

        internal bool Update(int id, string subject, string html)
        {
            string sql = "Update Emails Set html = @p0, subject = @p1 Where rowid = @p2";
            return Execute(sql, new object[] { html, subject, id }) == 1;
        }

        internal bool UpdateSubject(PkeeMail pkee, string subject)
        {
            string sql = "Update Emails Set subject = @p0 Where rowid = @p1 And subject = @p2";
            return Execute(sql, new object[] { subject, pkee.rowid, pkee.subject }) == 1;
        }

        internal bool UpdateHighlight(PkeeMail pkee)
        {
            string sql = "Update Emails Set highlight = @p0 Where rowid = @p1";
            return Execute(sql, new object[] { pkee.highlight, pkee.rowid }) == 1;
        }

        public bool Update(int id, string name, string email, string key)
        {
            string sql = "Update Emails Set name = '" + name + "',email = '" + email + "', key = '" + key + "' Where rowid = " + id;
            return Execute(sql) == 1;
        }

        // TODO caller should make sure there are no single quotes, maybe switch to backtick or something
        internal bool UpdateHtml(PkeeMail pkee)
        {
            string sql = $"Update Emails Set html = @p0 Where rowid = @p1";
            return Execute(sql, new object[] { pkee.html, pkee.rowid }) == 1;
        }

        internal bool UpdateText(PkeeMail pkee)
        {
            string sql = $"Update Emails Set text = @p0 Where rowid = @p1";
            return Execute(sql, new object[] { pkee.text, pkee.rowid }) == 1;
        }

        // to speed things up this does NOT include html/text  - not any more, need text for tooltip and that somehow up html... ??? TODO fix the 'open' to get the html?
        internal List<PkeeMail> GetAllEmails(DateTime? from, DateTime? to, string folder)
        {
            string sel = $"Select rowid, `from`, `to`, received_by, cc, read, ai, date, subject, text, folder, attachments, uid, highlight From Emails";
            if (string.Equals(folder, Drafts, StringComparison.OrdinalIgnoreCase))
                return hashList2PkeeList(base.Select($"{sel} Where folder = @p0 Order By date desc", new object[] { folder }));

            string sql = $"{sel} Where folder = '{folder}' And date >= @p0 And date <= @p1 Order By date desc";

            DateTime aaaato = new DateTime(to.Value.Year, to.Value.Month, to.Value.Day, 23, 59, 59).AddMilliseconds(999);

            long p0 = from != null ? Util.date2Unix((DateTime)from) : 0;
            long p1 = to != null ? Util.date2Unix((DateTime)aaaato) : 0; // 0 won't work! TODO

            return hashList2PkeeList(base.Select(sql, new object[] { p0, p1 }));
        }

        internal PkeeMail GetEmailByRowId(int rowid)
        {
            if (rowid <= 0)
                return null;
            const string sql = "Select rowid, `from`, `to`, received_by, cc, read, ai, date, subject, html, text, folder, attachments, uid, highlight From Emails Where rowid = @p0 Limit 1";
            var rows = base.Select(sql, new object[] { rowid });
            if (rows.Count == 0)
                return null;
            return hash2Pkee(rows[0]);
        }

        internal void LoadHtmlAndText(PkeeMail pkee)
        {
            string sql = $"Select html,text From Emails Where rowid = @p0";
            var rows = base.Select(sql, new object[] { pkee.rowid });
            if (rows.Count == 0)
                return;
            var row = rows[0];
            pkee.text = Fill("text", row);
            pkee.html = Fill("html", row);
        }


        internal List<PkeeMail> GetNewEmails(string received_by, int? lastrowid, string folder = "Inbox")
        {
            string sql = $"Select rowid,* From Emails Where rowid > @p0 And received_by = @p1 And folder = @p2 Order By date desc";
            long p0 = lastrowid == null ? -1 : lastrowid.Value;
            // long p0 = from != null ? Util.date2Unix((DateTime)from) : 0;
            // long p1 = to   != null ? Util.date2Unix((DateTime)to) : 0;

            return hashList2PkeeList(base.Select(sql, new object[] { p0, received_by, folder }));
        }


        // TODO which folder

        internal List<PkeeMail> GetLastReceivedBy(string received_by, string mailbox)
        {
            string sql = "Select rowid,* From Emails Where received_by = @p0 And folder = @p1 Order By rowid desc limit 1";
            return hashList2PkeeList(base.Select(sql, new object[] { received_by, mailbox }));
        }

        private List<PkeeMail> hashList2PkeeList(List<Hashtable> rows)
        {
            // Debug.WriteLine("remember! the hash function needs to be told what columns to grab");
            List<PkeeMail> mails = new List<PkeeMail>();
            for (int i = 0; i < rows.Count; i++)
            {
                mails.Add(hash2Pkee(rows[i]));
            }
            return mails;
        }

        PkeeMail hash2Pkee(Hashtable row)
        {
            PkeeMail pm = new PkeeMail();
            pm.rowid = Util.GetInt(row["rowid"]!);

            pm.uid = Fill("uid", row);
            pm.to = Fill("to", row);
            pm.from = Fill("from", row);
            pm.received_by = Fill("received_by", row);
            pm.read = Util.GetBool(row["read"]!);

            object value = row["date"]!;
            pm.date = Util.unix2DateTime(Util.GetInt(value));

            // Sent does not have ai
            if (row.ContainsKey("ai") && row["ai"]!.GetType() != typeof(DBNull))
                pm.ai = Util.GetBool(row["ai"]!);

            pm.cc = Fill("cc", row);
            pm.text = Fill("text", row);
            pm.html = Fill("html", row);
            pm.folder = Fill("folder", row);

            Object o = row["highlight"];
            if (o != null)
                pm.highlight = o.ToString().ToLower().Equals("true");

            if (row.ContainsKey("attachments") && row["attachments"]!.GetType() != typeof(DBNull))
                pm.attachments = getFkingList(row, "attachments");

            pm.subject = Fill("subject", row);

            return pm;
        }

        private string Fill(string field, Hashtable row)
        {
            if (row.ContainsKey(field) && row[field]!.GetType() != typeof(DBNull))
                return getFkingString(row, field);
            return string.Empty;
        }

        internal void Delete(int id, string mailbox)
        {
            string sql = $"Update Emails Set folder = 'Trash' Where rowid = {id} and folder = '{mailbox}'";
            if (mailbox.Equals("Spam") || mailbox.Equals("Trash"))
                sql = $"Delete From Emails Where rowid = {id} and folder = '{mailbox}'";
            Execute(sql);
        }

        internal void PurgeDeleted(long time_t)
        {
            string sql = $"Delete From Emails Where (folder = 'Deleted' or folder = 'Trash' or folder = 'Spam') and date < {time_t}";
            Execute(sql);
        }

        internal bool UpdateFolder(PkeeMail pkee, string folder)
        {
            string sql = "Update Emails Set folder = @p0 Where rowid = @p1";
            var success = Execute(sql, new object[] { folder, pkee.rowid }) == 1;
            if (success)
            {
                pkee.folder = folder;
            }
            return success;
        }

        internal void DeleteAll(string email)
        {
            Execute("Delete From Emails Where received_by = @p0", new object[] { email });
            Execute("Delete From Emails Where `from` = @p0", new object[] { email });
            // Removing an account intentionally resets its local download history.
            Execute("Delete From DeletedEmailHistory Where received_by = @p0", new object[] { email });
        }

        internal void DeleteOldDeleted()
        {
            var nowminus = DateTime.Now.AddDays(-30);
            long time_t = Util.date2Unix(nowminus);
            string sql = $"Delete From Emails Where (folder = 'Deleted' or folder = 'Trash' or folder = 'Spam') and date < {time_t}";
            var count = base.Execute(sql);
        }
    }
}
