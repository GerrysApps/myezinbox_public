using System.Data.SQLite;
using System.IO;
using HardMail;

var originalDirectory = Environment.CurrentDirectory;
var fixtureDirectory = Path.Combine(Path.GetTempPath(), "draft-autosave-" + Guid.NewGuid());
Directory.CreateDirectory(fixtureDirectory);
Environment.CurrentDirectory = fixtureDirectory;

try
{
    TestDatabaseDraftLifecycle();
    TestAutosaveTrackerStateMachine();
    Check(Logger.Instance.Errors.Count == 0, "Unexpected DB errors: " + string.Join(Environment.NewLine, Logger.Instance.Errors));
    Console.WriteLine("PASS: draft upsert, promotion to Sent, external-delete recovery, non-draft protection, and autosave state machine.");
}
finally
{
    Environment.CurrentDirectory = originalDirectory;
    GC.Collect();
    GC.WaitForPendingFinalizers();
    SQLiteConnection.ClearAllPools();
    Directory.Delete(fixtureDirectory, recursive: true);
}

void TestDatabaseDraftLifecycle()
{
    var table = new EmailsTable();

    // 1. First draft save inserts a single row and populates rowid/uid/folder.
    var draft = new PkeeMail
    {
        from = "gerry@example.com",
        to = "alice@exam", // partial recipient typed mid-draft
        cc = "",
        subject = "Half-hour draft",
        html = "<p>Paragraph 1</p>",
        text = "Paragraph 1",
        date = DateTime.Now.AddMinutes(-5),
        attachments = new List<string> { @"C:\docs\plan.pdf" }
    };
    Check(table.InsertOutgoing(draft, draft: true), "First draft save inserts");
    Check(draft.rowid > 0, "First draft save sets rowid");
    Check(!string.IsNullOrEmpty(draft.uid), "First draft save sets uid");
    Check(draft.folder == EmailsTable.Drafts, "Draft folder is Drafts");
    Check(CountByFolder(table, EmailsTable.Drafts) == 1, "Exactly 1 draft row after first save");

    int firstRowId = draft.rowid;
    string firstUid = draft.uid;

    // 2. Subsequent autosaves update the exact same row without creating duplicates.
    draft.to = "alice@example.com";
    draft.cc = "bob@example.com";
    draft.subject = "Half-hour draft (updated)";
    draft.html = "<p>Paragraph 1</p><p>Paragraph 2</p>";
    draft.text = "Paragraph 1\nParagraph 2";
    draft.date = DateTime.Now.AddMinutes(-2);
    draft.attachments.Add(@"C:\docs\budget.xlsx");

    Check(table.InsertOutgoing(draft, draft: true), "Second draft save updates");
    Check(draft.rowid == firstRowId, "Second draft save keeps same rowid");
    Check(draft.uid == firstUid, "Second draft save keeps same uid");
    Check(CountByFolder(table, EmailsTable.Drafts) == 1, "Still only 1 draft row after autosave update");

    var loaded = table.GetAllEmails(DateTime.Now.AddDays(-1), DateTime.Now.AddDays(1), EmailsTable.Drafts);
    Check(loaded.Count == 1, "GetAllEmails returns the single draft");
    table.LoadHtmlAndText(loaded[0]);
    Check(loaded[0].to == "alice@example.com", "Updated To persisted");
    Check(loaded[0].cc == "bob@example.com", "Updated Cc persisted");
    Check(loaded[0].subject == "Half-hour draft (updated)", "Updated Subject persisted");
    Check(loaded[0].html == "<p>Paragraph 1</p><p>Paragraph 2</p>", "Updated HTML persisted");
    Check(loaded[0].attachments.Count == 2 &&
          loaded[0].attachments[0] == @"C:\docs\plan.pdf" &&
          loaded[0].attachments[1] == @"C:\docs\budget.xlsx",
        "Draft preserves full attachment paths for later resume/send");

    // 2b. Reopening a draft via GetEmailByRowId loads full HTML/headers/attachments and updates same row on edit.
    var resumed = table.GetEmailByRowId(firstRowId);
    Check(resumed != null && resumed.rowid == firstRowId, "GetEmailByRowId loads existing draft");
    Check(resumed.html == "<p>Paragraph 1</p><p>Paragraph 2</p>", "GetEmailByRowId loads full HTML");
    Check(resumed.from == "gerry@example.com" && resumed.to == "alice@example.com" && resumed.cc == "bob@example.com", "GetEmailByRowId loads headers");
    resumed.html = "<p>Paragraph 1</p><p>Paragraph 2</p><p>Continued after reopen</p>";
    Check(table.InsertOutgoing(resumed, draft: true), "Editing resumed draft updates existing row");
    Check(resumed.rowid == firstRowId && CountByFolder(table, EmailsTable.Drafts) == 1, "Resumed draft edit creates zero duplicates");

    // 3. Empty/null recipient & subject + older (>30d) draft must still be visible in Drafts list.
    var emptyDraft = new PkeeMail
    {
        from = null,
        to = null,
        cc = null,
        subject = null,
        html = "<p>Note to self</p>",
        text = null,
        date = DateTime.Now.AddDays(-45),
        attachments = null
    };
    Check(table.InsertOutgoing(emptyDraft, draft: true), "Null-field draft inserts cleanly");
    Check(emptyDraft.rowid > 0 && emptyDraft.rowid != firstRowId, "Second draft gets distinct rowid");
    Check(emptyDraft.uid != firstUid, "Concurrent drafts get distinct uids");
    Check(CountByFolder(table, EmailsTable.Drafts) == 2, "Two distinct drafts exist independently");
    var allDrafts = table.GetAllEmails(DateTime.Now.AddDays(-30), DateTime.Now, EmailsTable.Drafts);
    Check(allDrafts.Count == 2, "Drafts list includes drafts older than the 30-day inbox date filter");

    // 4. Promoting a resumed draft to Sent moves that exact row from Drafts to Sent with filename-only attachments.
    resumed.html = "<p>Final sent body</p>";
    resumed.date = DateTime.Now;
    Check(table.InsertOutgoing(resumed, draft: false), "Promoting resumed draft to Sent succeeds");
    Check(resumed.rowid == firstRowId, "Promotion keeps same rowid");
    Check(resumed.folder == EmailsTable.Sent, "Folder updated to Sent");
    Check(CountByFolder(table, EmailsTable.Drafts) == 1, "Sent draft no longer in Drafts");
    Check(CountByFolder(table, EmailsTable.Sent) == 1, "Exactly 1 row in Sent");
    var sentRow = table.GetEmailByRowId(firstRowId);
    Check(sentRow != null && sentRow.folder == EmailsTable.Sent &&
          sentRow.attachments.Count == 2 && sentRow.attachments[0] == "plan.pdf" && sentRow.attachments[1] == "budget.xlsx",
        "Sent row stores filename-only attachments");

    // 5. External deletion recovery: if a draft row was deleted while compose stayed open, next autosave re-inserts it.
    table.Execute("DELETE FROM Emails WHERE rowid = @p0", new object[] { emptyDraft.rowid });
    Check(CountByFolder(table, EmailsTable.Drafts) == 0, "Draft deleted externally");
    emptyDraft.html = "<p>Recovered content</p>";
    Check(table.InsertOutgoing(emptyDraft, draft: true), "Autosave recovers after external delete");
    Check(emptyDraft.rowid > 0, "Recovery assigns valid rowid");
    Check(CountByFolder(table, EmailsTable.Drafts) == 1, "Recovered draft exists in Drafts");
    var recovered = table.Select("SELECT html, folder FROM Emails WHERE rowid = @p0", new object[] { emptyDraft.rowid });
    Check(recovered.Count == 1 && (string)recovered[0]["html"] == "<p>Recovered content</p>" && (string)recovered[0]["folder"] == EmailsTable.Drafts,
        "Recovered draft has updated HTML in Drafts");

    // 6. Safety guard: InsertOutgoing must NEVER overwrite a non-Drafts row (e.g. an Inbox or Sent row).
    var inbox = new PkeeMail
    {
        uid = "inbox-msg.gerry@example.com",
        from = "friend@example.com",
        to = "gerry@example.com",
        received_by = "gerry@example.com",
        subject = "Original Inbox Subject",
        html = "<p>Original Inbox</p>",
        text = "Original Inbox",
        date = DateTime.Now
    };
    Check(table.InsertReceivedEmail(inbox, EmailsTable.Inbox), "Inbox email inserts");
    var rogueDraft = new PkeeMail
    {
        rowid = inbox.rowid,
        from = "gerry@example.com",
        to = "someone@example.com",
        subject = "Attempted overwrite",
        html = "<p>Draft</p>",
        date = DateTime.Now
    };
    Check(table.InsertOutgoing(rogueDraft, draft: true), "InsertOutgoing falls back to insert instead of overwriting Inbox");
    Check(rogueDraft.rowid != inbox.rowid, "Fallback creates a new rowid rather than mutating Inbox row");
    var inboxCheck = table.Select("SELECT subject, folder FROM Emails WHERE rowid = @p0", new object[] { inbox.rowid });
    Check((string)inboxCheck[0]["subject"] == "Original Inbox Subject" && (string)inboxCheck[0]["folder"] == EmailsTable.Inbox, "Inbox row remains untouched");
}

void TestAutosaveTrackerStateMachine()
{
    var tracker = new DraftAutosaveTracker();
    var initial = new DraftSnapshot("gerry@example.com", "", "", "", "<br><hr>Powered by myezinbox", Array.Empty<string>());
    tracker.BeginSession(initial);

    // 1. Untouched compose window (including temporary subject whitespace padding) is not dirty.
    var paddedUntouched = new DraftSnapshot("gerry@example.com", "", "", "   \r\n   ", "<br><hr>Powered by myezinbox", Array.Empty<string>());
    Check(!tracker.ShouldSave(paddedUntouched), "Untouched compose should not trigger autosave");
    Check(!tracker.HasActiveDraft(paddedUntouched), "Untouched compose has no active draft");

    // 2. TinyMCE HTML normalization updates HTML baseline without falsely marking dirty.
    string tinyNormalized = "<p>&nbsp;</p>\n<hr>\n<p>Powered by myezinbox</p>";
    tracker.MarkEditorLoaded(tinyNormalized);
    var normalizedSnapshot = new DraftSnapshot("gerry@example.com", "", "", "", tinyNormalized, Array.Empty<string>());
    Check(!tracker.ShouldSave(normalizedSnapshot), "TinyMCE normalization alone should not mark dirty");

    // 3. Typing body marks dirty; after saving, same snapshot skips redundant DB write.
    var editedBody = normalizedSnapshot.WithHtml("<p>Hello world</p>\n<hr>\n<p>Powered by myezinbox</p>");
    Check(tracker.ShouldSave(editedBody), "Edited body triggers autosave");
    Check(tracker.HasActiveDraft(editedBody), "Edited body counts as active draft");
    tracker.MarkSaved(editedBody);
    Check(!tracker.ShouldSave(editedBody), "Unchanged snapshot after save skips duplicate DB write");
    Check(tracker.HasActiveDraft(editedBody), "Already-saved draft remains active for exit protection");

    // 4. Subsequent edit triggers update.
    var editedMore = new DraftSnapshot("gerry@example.com", "alice@example.com", "", "Status update", editedBody.Html, new[] { @"C:\a.txt" });
    Check(tracker.ShouldSave(editedMore), "Header/attachment edit triggers autosave update");
    tracker.MarkSaved(editedMore);
    Check(!tracker.ShouldSave(editedMore), "Saved header/attachment edit clears dirty flag");

    // 5. Early header edit made BEFORE TinyMCE finishes loading survives MarkEditorLoaded.
    var earlyTracker = new DraftAutosaveTracker();
    earlyTracker.BeginSession(initial);
    earlyTracker.MarkEditorLoaded(tinyNormalized);
    var earlySubjectEdit = new DraftSnapshot("gerry@example.com", "", "", "Typed early", tinyNormalized, Array.Empty<string>());
    Check(earlyTracker.ShouldSave(earlySubjectEdit), "Subject typed before TinyMCE loaded still counts as dirty");

    // 6. Send lifecycle: TryBeginSend pauses autosave; CancelSend (SMTP failure) restores it; MarkFinalized ends it.
    Check(tracker.TryBeginSend(), "TryBeginSend succeeds");
    Check(!tracker.TryBeginSend(), "Duplicate TryBeginSend blocked");
    var postSendEdit = editedMore.WithHtml("<p>More text</p>");
    Check(!tracker.ShouldSave(postSendEdit), "Autosave blocked while sending");

    tracker.CancelSend();
    Check(tracker.ShouldSave(postSendEdit), "Failed send re-enables autosave");
    Check(tracker.HasActiveDraft(postSendEdit), "Failed send keeps active draft");

    tracker.MarkFinalized();
    Check(!tracker.ShouldSave(postSendEdit), "Finalized draft never saves again");
    Check(!tracker.HasActiveDraft(postSendEdit), "Finalized draft no longer blocks app exit");
}

static int CountByFolder(EmailsTable table, string folder)
{
    var rows = table.Select("SELECT COUNT(*) AS cnt FROM Emails WHERE folder = @p0", new object[] { folder });
    return Convert.ToInt32(rows[0]["cnt"]);
}

static void Check(bool condition, string description)
{
    if (!condition)
        throw new Exception("FAIL: " + description);
}
