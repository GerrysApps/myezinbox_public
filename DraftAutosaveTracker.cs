using System;
using System.Collections.Generic;

namespace HardMail
{
    internal readonly struct DraftSnapshot : IEquatable<DraftSnapshot>
    {
        internal string From { get; }
        internal string To { get; }
        internal string Cc { get; }
        internal string Subject { get; }
        internal string Html { get; }
        internal string Attachments { get; }

        internal DraftSnapshot(string from, string to, string cc, string subject, string html, IEnumerable<string> attachments)
            : this(from, to, cc, subject, html, attachments == null ? string.Empty : string.Join("\n", attachments))
        {
        }

        internal DraftSnapshot(string from, string to, string cc, string subject, string html, string attachments)
        {
            From = (from ?? string.Empty).Trim();
            To = (to ?? string.Empty).Trim();
            Cc = (cc ?? string.Empty).Trim();
            Subject = (subject ?? string.Empty).Trim();
            Html = html ?? string.Empty;
            Attachments = attachments ?? string.Empty;
        }

        internal DraftSnapshot WithHtml(string html)
        {
            return new DraftSnapshot(From, To, Cc, Subject, html, Attachments);
        }

        public bool Equals(DraftSnapshot other)
        {
            return string.Equals(From, other.From, StringComparison.Ordinal) &&
                   string.Equals(To, other.To, StringComparison.Ordinal) &&
                   string.Equals(Cc, other.Cc, StringComparison.Ordinal) &&
                   string.Equals(Subject, other.Subject, StringComparison.Ordinal) &&
                   string.Equals(Html, other.Html, StringComparison.Ordinal) &&
                   string.Equals(Attachments, other.Attachments, StringComparison.Ordinal);
        }

        public override bool Equals(object obj) => obj is DraftSnapshot other && Equals(other);

        public override int GetHashCode() => HashCode.Combine(From, To, Cc, Subject, Html, Attachments);
    }

    internal sealed class DraftAutosaveTracker
    {
        private volatile bool _sessionStarted;
        private volatile bool _editorContentLoaded;
        private volatile bool _hasSavedDraft;
        private volatile bool _isSending;
        private volatile bool _isFinalized;

        internal bool SessionStarted => _sessionStarted;
        internal bool EditorContentLoaded => _editorContentLoaded;
        internal bool HasSavedDraft => _hasSavedDraft;
        internal bool IsSending => _isSending;
        internal bool IsFinalized => _isFinalized;

        internal DraftSnapshot InitialSnapshot { get; private set; }
        internal DraftSnapshot LastSavedSnapshot { get; private set; }

        internal void BeginSession(DraftSnapshot initial)
        {
            _sessionStarted = true;
            _editorContentLoaded = false;
            _hasSavedDraft = false;
            _isSending = false;
            _isFinalized = false;
            InitialSnapshot = initial;
            LastSavedSnapshot = default;
        }

        internal void MarkEditorLoaded(string normalizedEditorHtml)
        {
            if (!_sessionStarted)
                return;

            _editorContentLoaded = true;
            // Only replace baseline Html with TinyMCE's normalized representation;
            // keep initial From/To/Cc/Subject/Attachments so early header edits still count as dirty.
            InitialSnapshot = InitialSnapshot.WithHtml(normalizedEditorHtml);
        }

        internal bool ShouldSave(DraftSnapshot current)
        {
            if (!_sessionStarted || _isFinalized || _isSending)
                return false;

            if (!_hasSavedDraft)
                return !current.Equals(InitialSnapshot);

            return !current.Equals(LastSavedSnapshot);
        }

        internal bool HasActiveDraft(DraftSnapshot current)
        {
            if (!_sessionStarted || _isFinalized)
                return false;

            return _hasSavedDraft || !current.Equals(InitialSnapshot);
        }

        internal void MarkSaved(DraftSnapshot saved)
        {
            if (!_sessionStarted)
                return;

            _hasSavedDraft = true;
            LastSavedSnapshot = saved;
        }

        internal bool TryBeginSend()
        {
            if (!_sessionStarted || _isFinalized || _isSending)
                return false;

            _isSending = true;
            return true;
        }

        internal void CancelSend()
        {
            _isSending = false;
        }

        internal void MarkFinalized()
        {
            _isFinalized = true;
            _isSending = false;
        }
    }
}
