using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Threading;

namespace HardMail
{
    public partial class ComposeWindow : Window
    {
        private static readonly List<ComposeWindow> _openWindows = new List<ComposeWindow>();

        private DispatcherTimer _initTimer;
        private string _baseTitle = "Compose...";
        private int _initialDraftRowId = -1;
        private bool _allowClose;
        private bool _closingInProgress;
        private bool _isClosed;

        public ComposeWindow()
        {
            InitializeComponent();
            if (MainWindow.Instance != null)
            {
                this.Height = MainWindow.Instance.Height - 25;
                this.Width = MainWindow.Instance.Width - 25;
            }
            _emailView._windowParent = this;
            _openWindows.Add(this);
            Closing += ComposeWindow_Closing;
            Closed += ComposeWindow_Closed;
        }

        internal static List<ComposeWindow> GetOpenWindows()
        {
            var active = new List<ComposeWindow>();
            for (int i = 0; i < _openWindows.Count; i++)
            {
                var window = _openWindows[i];
                if (!window._isClosed && !window._emailView.IsDraftFinalized)
                    active.Add(window);
            }
            return active;
        }

        internal static ComposeWindow FindOpenDraftWindow(int rowid)
        {
            if (rowid <= 0)
                return null;

            for (int i = 0; i < _openWindows.Count; i++)
            {
                var window = _openWindows[i];
                if (window._isClosed || window._emailView.IsDraftFinalized)
                    continue;
                if (window._initialDraftRowId == rowid || window._emailView.DraftRowId == rowid)
                    return window;
            }
            return null;
        }

        internal void InitDraft(PkeeMail draft)
        {
            if (draft == null)
            {
                InitView();
                return;
            }

            _initialDraftRowId = draft.rowid;
            _emailView._emailTop.SetFrom(string.IsNullOrEmpty(draft.from) ? Reggy.GetComposeDefault() : draft.from);
            _baseTitle = string.IsNullOrWhiteSpace(draft.subject)
                ? "Draft..."
                : $"Draft: {draft.subject.Trim()}";
            Title = _baseTitle;

            _initTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _initTimer.Tick += (sender, args) =>
            {
                _initTimer.Stop();
                if (_isClosed)
                    return;
                _emailView.ResumeDraft(draft);
            };
            _initTimer.Start();
        }

        internal void InitView(PkeeMail reply = null, bool forward = false, bool replyAll = false)
        {
            _emailView._emailTop.SetFrom(Reggy.GetComposeDefault());

            if (reply != null)
                _baseTitle = forward ? "Forward..." : replyAll ? "Reply All..." : "Reply...";
            else
                _baseTitle = "Compose...";
            Title = _baseTitle;

            _initTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _initTimer.Tick += (sender, args) =>
            {
                _initTimer.Stop();
                if (_isClosed)
                    return;
                _emailView.Compose(reply, forward, replyAll);
            };
            _initTimer.Start();
        }

        internal void SetDraftSavedTimestamp(DateTime savedAt)
        {
            if (_isClosed)
                return;
            Dispatcher.InvokeAsync(() =>
            {
                if (!_isClosed)
                    Title = $"{_baseTitle}  (Draft saved {savedAt:h:mm tt})";
            });
        }

        internal void CloseWithoutSavingDraft()
        {
            _allowClose = true;
            _initTimer?.Stop();
            _emailView.StopDraftAutosave();
            if (!_isClosed)
                Close();
        }

        internal async Task<(bool hasDraft, bool isSending)> FlushDraftForAppExitAsync()
        {
            if (_isClosed || _emailView.IsDraftFinalized)
                return (false, false);

            if (_emailView.IsSending)
                return (true, true);

            await _emailView.SaveDraftIfNeededAsync(notifyMainStatus: false);
            bool hasDraft = await _emailView.HasActiveDraftAsync();
            return (hasDraft, _emailView.IsSending);
        }

        private void ComposeWindow_Closing(object sender, CancelEventArgs e)
        {
            if (_allowClose || _emailView.IsDraftFinalized)
            {
                _initTimer?.Stop();
                _emailView.StopDraftAutosave();
                return;
            }

            if (_emailView.IsSending)
            {
                e.Cancel = true;
                return;
            }

            e.Cancel = true;
            if (_closingInProgress)
                return;

            _closingInProgress = true;
            _initTimer?.Stop();
            SaveDraftAndCloseAsync();
        }

        private async void SaveDraftAndCloseAsync()
        {
            try
            {
                await _emailView.SaveDraftOnCloseAsync();
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("SaveDraftAndCloseAsync failed: " + ex);
            }
            finally
            {
                _allowClose = true;
                _closingInProgress = false;
                if (!_isClosed)
                    Close();
            }
        }

        private void ComposeWindow_Closed(object sender, EventArgs e)
        {
            _isClosed = true;
            _initTimer?.Stop();
            _emailView.StopDraftAutosave();
            _openWindows.Remove(this);
        }
    }
}
