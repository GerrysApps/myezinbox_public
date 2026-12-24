using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using System.Threading;
using System.Threading.Tasks;
using System.Diagnostics;
using System.Windows.Media;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using Windows.Data.Html;
using Microsoft.Win32;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.Wpf;
using System.IO;
#nullable disable

namespace HardMail
{
    public partial class EmailView : UserControl
    {
        public static string _copyright = "Copyright (c) 2023 - 2025 GerrysApps.com All rights reserved";

        public int row = 0;
        private bool _viewingText = false; // if it is not text then html

        internal PkeeMail _pkee = null!;

        private WebView2 _bowser = null;

        internal EmailListControl _listParent;
        internal ComposeWindow _windowParent;
        internal bool _open = false;

        // fix the scroll wheel problem using Control.ReflectMessage()
        //		http://stackoverflow.com/questions/6036918/how-to-forward-messages-eg-mouse-wheel-to-another-control-without-stealing-fo

        // TODO should actually consider overall size available as well
        private int _MinDivider = 6; // is the minimum size, which is (current size)/MinDivider. So 2 means 50% of the window, 4 means 25%, etc.

        private List<string> _attaches = new List<string>(); // TODO need to clear sometimes?

        private System.Timers.Timer _sendemailtimer = new System.Timers.Timer(50);

        private readonly DraftAutosaveTracker _draftTracker = new DraftAutosaveTracker();
        private readonly SemaphoreSlim _draftSaveLock = new SemaphoreSlim(1, 1);
        private DispatcherTimer _draftAutosaveTimer;
        private PkeeMail _mailToSend;

        internal static readonly TimeSpan DraftAutosaveInterval = TimeSpan.FromSeconds(15);

        private bool _edit = false;

        private bool _aiRequestPending;
        private bool _aiButtonWasEnabled;

        private bool _created = false;
        private object _tooltip = string.Empty;

        // this constructor just for xaml edit I think (?)
        public EmailView()
        {
            InitializeComponent();
            Init(elc: null, height: 500);
        }

        public EmailView(EmailListControl elc, double height = 0)
        {
            InitializeComponent();
            Init(elc, height);
        }


        internal void Init(EmailListControl elc, double height = 0)
        {
            _listParent = elc;
            if (height > 0)
                Height = height; // used by reply, maybe by compose(?)

            _emailTop.BookButton.Click += BookButtonClick;

            _emailTop.ReplyButton.Click += ReplyButtonClick;
            _emailTop.AIButton.Click += AIButtonClick;
            _emailTop.SendButton.Click += SendButtonClick; //  += lbSend_MouseDownAsync;
            _emailTop.EditButton.Click += EditButtonClick;
            _emailTop.SaveButton.Click += SaveButtonClick;

            _emailTop.DeleteButton.Click += DeleteButtonClick;
            _emailTop.CancelButton.Click += CancelButtonClick;

            _emailTop._tbSubject.TextChanged += SubjectTextChanged;

            _emailTop.LabelApplied = () =>
            {
                if (_listParent != null && _pkee != null &&
                    !string.Equals(_pkee.folder, MainWindow._mailbox, StringComparison.OrdinalIgnoreCase))
                {
                    _listParent._emailStack.Children.Remove(this);
                }
            };

            _emailTop.OpenDraftRequested = () =>
            {
                if (_listParent != null && _pkee != null &&
                    string.Equals(_pkee.folder, EmailsTable.Drafts, StringComparison.OrdinalIgnoreCase))
                {
                    if (_open)
                        HideButtonClickAsync(this, null);
                    _listParent.OpenDraft(_pkee);
                }
            };

            // register timer handler
            _sendemailtimer.Elapsed += async (sender, args) =>
            {
                _SendEmailInBackground();
            };

        }



        // already not loading emails - but this speed up startup even more
        // TODO  this can create the browser on the fly, no need to hardcode into xaml?  -> I'm pretty sure this is already implemented
        // this is so the browser remembers across launches -- this is implemented already in CreateBowserAsync()
        private async Task InitializeWebView2Async()
        {
            // 1. Choose a user data folder path.  This is *crucial*.
            // make this constant and unique per user (just like our other stuff)
            string userDataFolder = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MyWebView2App",  // A subfolder for your app's data
                "WebView2UserData" // A subfolder specifically for WebView2
            );

            // Ensure the directory exists.
            Directory.CreateDirectory(userDataFolder);

            // 2. Create the CoreWebView2Environment with the user data folder.
            var env = await CoreWebView2Environment.CreateAsync(null, userDataFolder, null);

            // 3. Ensure the WebView2 control is initialized with the environment. this is for all webview2 obviously
            await _bowser.EnsureCoreWebView2Async(env);

            // 4. Now you can navigate to a URL.
            // _bowser.Source = new Uri("https://www.example.com");
        }

        // TODO remove all registration of handlers from xaml god damn it
        protected void SubjectTextChanged(object sender, TextChangedEventArgs e)
        {
            if (_pkee == null)
                return;
            if (_emailTop._compose || _emailTop._reply)
                return;
            if (_pkee.rowid < 0)
                return;
            TextBox subject = sender as TextBox;
            if (subject.Text == _pkee.subject)
                return;
            new EmailsTable().UpdateSubject(_pkee, subject.Text);
            _pkee.subject = subject.Text;
        }

        protected void ReplyButtonClick(object sender, RoutedEventArgs e)
        {
            ModifierKeys modifiers = Keyboard.Modifiers;
            HideButtonClickAsync(sender, e);

            bool forward = modifiers == ModifierKeys.Control;
            bool replyAll = modifiers == ModifierKeys.Shift;
            _listParent.Compose(_pkee, forward, replyAll); // ffff  this._pkee);
        }

        protected async void AIButtonClick(object sender, RoutedEventArgs e)
        {
            if (_aiRequestPending || _edit)
                return;
            if (!SetupControl.AIReady())
            {
                MessageBox.Show("AI is not configured. Open Settings and setup AI", "Hold on there a sec...");
                return;
            }
            if (!TryBeginAIRequest())
                return;

            bool composing = _emailTop._compose || _emailTop._reply;
            try
            {
                if (composing)
                {
                    string htm = await GetEditorContentHtml();
                    if (string.IsNullOrEmpty(htm))
                    {
                        Logger.Instance.Error("Failed to get html content for compose/reply!");
                        htm = await GetEditorContentText();
                        if (string.IsNullOrEmpty(htm))
                            return;
                    }

                    int poweredby = htm.IndexOf("\n<hr>\n<p>Powered by <a href=");
                    if (poweredby < 0)
                        poweredby = htm.IndexOf("<p><br><br>Powered by <a href=");
                    if (poweredby < 0)
                        poweredby = htm.IndexOf("<p>Powered by <a href=");
                    if (poweredby < 0)
                        poweredby = htm.IndexOf("Powered by myezinbox");
                    if (poweredby < 0)
                    {
                        MessageBox.Show("Unable to find 'Powered by myezinbox footer', it is required to optimize AI processing", "Unable to process with AI");
                        return;
                    }

                    string firstBit = htm.Substring(0, poweredby - 1);
                    string lastBit = htm.Substring(poweredby);
                    if (!IsLoaded)
                        return;
                    var editedPrompt = await GetEditedPromptAsync(false);
                    if (editedPrompt == null || !IsLoaded)
                        return;

                    _emailTop.SetAIBusy(true);
                    var response = await (await AiService.CreateAsync()).FixCrappyEmail(firstBit, editedPrompt);
                    if (!IsLoaded)
                        return;

                    response = Util.CleanHtmlStrict(response);
                    string rejoined = Util.CleanHtmlStrict($"{response} {lastBit}");
                    rejoined = Util.EscapeSingleQuotes(rejoined);
                    WV2Helper.SetContent(_bowser, rejoined);
                    return;
                }

                string html = Util.CleanHtmlStrict(_pkee.html);
                string plaintext = _pkee.text;
                if (string.IsNullOrEmpty(plaintext))
                {
                    plaintext = HtmlUtilities.ConvertToText(html);
                    plaintext = Regex.Replace(plaintext, "\x00", "");
                }

                var readPrompt = await GetEditedPromptAsync(true);
                if (readPrompt == null || !IsLoaded)
                    return;

                _emailTop.SetAIBusy(true);
                MainWindow.Instance.TitleMessageThreadSafe("AI is working, one moment please...", tooltip: false, timestamp: false);
                var results = await (await AiService.CreateAsync()).ProcessEmail(plaintext, readPrompt);
                if (!IsLoaded)
                    return;

                ProcessResults(_pkee, results);
                _LoadHtmlIntoBrowser(_pkee.uid, _pkee.html);
                _Scroll2Top();
            }
            catch (Exception ex)
            {
                _emailTop.SetAIBusy(false);
                var msg = "Failed to get AI's attention, check your account and try again later";
                Logger.Instance.Error($"{msg} {ex.Message}");
                if (IsLoaded)
                {
                    if (!composing)
                        _LoadHtmlIntoBrowser(_pkee.uid, _pkee.html);
                    MessageBox.Show(ex.Message, msg);
                    MainWindow.Instance.TitleMessageThreadSafe(msg, tooltip: false, timestamp: false);
                }
            }
            finally
            {
                EndAIRequest();
            }
        }

        private async Task<string> GetEditedPromptAsync(bool read)
        {
            // show a popup to allow the user to edit the prompt
            var tcs = new TaskCompletionSource<bool>();
            string? editedPrompt = null;
            var promptEditor = new PromptEditor(read);
            var popup = new System.Windows.Controls.Primitives.Popup
            {
                Child = promptEditor,
                PlacementTarget = _emailTop.AIButton,
                Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
                HorizontalOffset = (promptEditor.Width * -1) + _emailTop.AIButton.ActualWidth,
                VerticalOffset = 7,
                StaysOpen = false // auto-close when user clicks outside
            };

            promptEditor.Closed += (success, prompt) =>
            {
                popup.IsOpen = false;
                editedPrompt = success ? prompt : null;
                tcs.TrySetResult(success);
            };

            // handle popup closing (e.g., user clicked outside)
            popup.Closed += (s, args) =>
            {
                tcs.TrySetResult(false); // treat as cancel
            };

            RoutedEventHandler unloaded = (_, _) =>
            {
                popup.IsOpen = false;
                tcs.TrySetResult(false);
            };
            Unloaded += unloaded;
            try
            {
                popup.IsOpen = true;
                bool proceed = await tcs.Task;
                return proceed ? editedPrompt : null;
            }
            finally
            {
                Unloaded -= unloaded;
                popup.IsOpen = false;
            }
        }

        internal bool TryBeginAIRequest()
        {
            if (_aiRequestPending)
                return false;
            _aiRequestPending = true;
            _aiButtonWasEnabled = _emailTop.AIButton.IsEnabled;
            _emailTop.AIButton.IsEnabled = false;
            return true;
        }

        internal void EndAIRequest()
        {
            _emailTop.SetAIBusy(false);
            if (!_aiRequestPending)
                return;
            _aiRequestPending = false;
            _emailTop.AIButton.IsEnabled = _aiButtonWasEnabled;
            if (!_emailTop._compose && !_emailTop._reply && _pkee?.ai == true)
                _emailTop.AIButton.Visibility = Visibility.Collapsed;
        }

        internal void ProcessResults(PkeeMail pkee, string results)
        {
            if (results != null && results.IndexOf("<") == -1 && results.IndexOf(">") == -1)
            {
                // no HTML, change newlines to breaks
                // TODO must be a Util for this
                results = results.Replace("\r\n", "<br>");
                results = results.Replace("\n", "<br>");
                results = results.Replace("\r", "<br>");
                results = $"<div>{results}</div>";
            }

            if (results != null)
            {
                results = Util.InsertAtTop($"{results}<hr><hr><hr>", pkee.html);
                pkee.html = results;

                var et = new EmailsTable();
                et.UpdateHtml(pkee);
                et.MarkAIed(pkee.rowid);
                pkee.ai = true;

                _emailTop.SetAIProcessed(true);
            }
            else
            {
                // failed
                // results = pkee.html;
            }
        }


        private string _WriteBrowserFile(string uid, string html, string suffix)
        {
            var filepath = HATHelper.CreateHtmlDocument(uid, html);
            return filepath;
        }

        private void _LoadHtmlIntoBrowser(string uid, string html)
        {
            try
            {
                var file = _WriteBrowserFile(uid, html, "html");
                // _bowser.CoreWebView2.Navigate(file);
                WV2Helper.Navigate2(_bowser, file);
            }
            catch (Exception ex)
            {
                Logger.Instance.Error($"problem viewing {uid}, {ex.Message}");
                MessageBox.Show("Sorry, can you try that again", "Opps!");
            }
        }

        private void _Scroll2Top()
        {
            string script = @"
                window.onload = function() {
                    document.body.scrollTo({ top: 0, behavior: 'smooth' });
                }
            ";
            //await _bowser.CoreWebView2.E xecuteScriptAsync(script);
            WV2Helper.ExecuteScript(_bowser, script);
        }

        internal bool IsDraftFinalized => _draftTracker.IsFinalized;
        internal bool IsSending => _draftTracker.IsSending;
        internal bool HasSavedDraft => _draftTracker.HasSavedDraft;
        internal int DraftRowId => _pkee?.rowid ?? -1;

        private bool IsComposingOrReplying => _emailTop != null && (_emailTop._compose || _emailTop._reply);

        private void StartDraftAutosave()
        {
            if (!IsComposingOrReplying || _draftTracker.IsFinalized || _draftTracker.IsSending)
                return;

            if (_draftAutosaveTimer == null)
            {
                _draftAutosaveTimer = new DispatcherTimer { Interval = DraftAutosaveInterval };
                _draftAutosaveTimer.Tick += async (sender, args) =>
                {
                    await SaveDraftIfNeededAsync(notifyMainStatus: false);
                };
            }

            if (!_draftAutosaveTimer.IsEnabled)
                _draftAutosaveTimer.Start();
        }

        internal void StopDraftAutosave()
        {
            _draftAutosaveTimer?.Stop();
        }

        private DraftSnapshot BuildDraftSnapshot(string html)
        {
            return new DraftSnapshot(
                _emailTop.From(),
                _emailTop.tbToFromEmail.Text,
                _emailTop.tbToCCEmail.Text,
                _emailTop._tbSubject.Text,
                html,
                _attaches);
        }

        private async Task<string> ReadDraftHtmlAsync()
        {
            if (_draftTracker.EditorContentLoaded)
            {
                string liveHtml = await WV2Helper.TryGetTinyContentAsync(_bowser);
                if (liveHtml != null)
                    return liveHtml;
            }
            return _pkee?.html ?? string.Empty;
        }

        private static string TryHtmlToText(string html)
        {
            if (string.IsNullOrEmpty(html))
                return string.Empty;
            try
            {
                return HATHelper.Html2Text(html);
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("TryHtmlToText failed: " + ex.Message);
                return string.Empty;
            }
        }

        internal async Task<bool> SaveDraftIfNeededAsync(bool notifyMainStatus = false)
        {
            if (!IsComposingOrReplying || _pkee == null || _draftTracker.IsFinalized || _draftTracker.IsSending)
                return false;

            await _draftSaveLock.WaitAsync();
            try
            {
                return await SaveDraftCoreLockedAsync(notifyMainStatus);
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("SaveDraftIfNeededAsync failed: " + ex);
                return false;
            }
            finally
            {
                _draftSaveLock.Release();
            }
        }

        internal async Task<bool> SaveDraftOnCloseAsync()
        {
            StopDraftAutosave();
            if (!IsComposingOrReplying || _pkee == null || _draftTracker.IsFinalized || _draftTracker.IsSending)
                return false;

            await _draftSaveLock.WaitAsync();
            try
            {
                bool saved = await SaveDraftCoreLockedAsync(notifyMainStatus: true);
                _draftTracker.MarkFinalized();
                return saved;
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("SaveDraftOnCloseAsync failed: " + ex);
                return false;
            }
            finally
            {
                _draftSaveLock.Release();
            }
        }

        internal async Task<bool> HasActiveDraftAsync()
        {
            if (!IsComposingOrReplying || _pkee == null || _draftTracker.IsFinalized)
                return false;
            if (_draftTracker.HasSavedDraft)
                return true;

            string html = await ReadDraftHtmlAsync();
            return _draftTracker.HasActiveDraft(BuildDraftSnapshot(html));
        }

        private async Task<bool> SaveDraftCoreLockedAsync(bool notifyMainStatus)
        {
            if (!IsComposingOrReplying || _pkee == null || _draftTracker.IsFinalized || _draftTracker.IsSending)
                return false;

            string html = await ReadDraftHtmlAsync();
            DraftSnapshot current = BuildDraftSnapshot(html);
            if (!_draftTracker.ShouldSave(current))
                return false;

            _pkee.from = current.From;
            _pkee.to = current.To;
            _pkee.cc = current.Cc;
            _pkee.bcc = string.Empty;
            _pkee.subject = _emailTop._tbSubject.Text ?? string.Empty;
            _pkee.html = html;
            _pkee.text = TryHtmlToText(html);
            _pkee.attachments = new List<string>(_attaches);
            _pkee.date = DateTime.Now;

            if (!new EmailsTable().InsertOutgoing(_pkee, draft: true))
                return false;

            _draftTracker.MarkSaved(current);
            _windowParent?.SetDraftSavedTimestamp(_pkee.date);
            EmailListControl.Instance?.UpdateDraftInList(_pkee);
            if (notifyMainStatus)
                MainWindow.Instance?.TitleMessageThreadSafe("Draft saved", tooltip: false, timestamp: false);

            return true;
        }

        protected async void SendButtonClick(object sender, RoutedEventArgs e)
        {
            if (_draftTracker.IsSending || _draftTracker.IsFinalized)
                return;

            StopDraftAutosave();
            await _draftSaveLock.WaitAsync();
            bool lockHeld = true;
            try
            {
                if (_draftTracker.IsSending || _draftTracker.IsFinalized)
                    return;

                if (_pkee == null)
                    _pkee = new PkeeMail();

                string from = _emailTop.From();
                string subject = _emailTop._tbSubject.Text ?? string.Empty;
                string resolvedTo = _emailTop._getTo(0, false);
                string resolvedCc = _emailTop._getTo(1, false);
                string resolvedBcc = _emailTop._getTo(2, false);
                string html = await ReadDraftHtmlAsync();
                string text = TryHtmlToText(html);

                var candidate = new PkeeMail
                {
                    from = from,
                    to = resolvedTo,
                    cc = resolvedCc,
                    bcc = resolvedBcc,
                    subject = subject,
                    html = html,
                    text = text,
                    date = DateTime.Now,
                    attachments = new List<string>(_attaches)
                };

                if (!EmailUtil.ValidTo(candidate))
                {
                    await SaveDraftCoreLockedAsync(notifyMainStatus: false);
                    _draftSaveLock.Release();
                    lockHeld = false;
                    MessageBox.Show("Please enter at least one valid recipient email address.", "Cannot Send");
                    StartDraftAutosave();
                    return;
                }

                if (!_draftTracker.TryBeginSend())
                    return;

                // Persist unencrypted content in Drafts first so nothing is lost if SMTP fails.
                _pkee.from = from;
                _pkee.to = resolvedTo;
                _pkee.cc = resolvedCc;
                _pkee.bcc = resolvedBcc;
                _pkee.subject = subject;
                _pkee.html = html;
                _pkee.text = text;
                _pkee.attachments = new List<string>(_attaches);
                _pkee.date = DateTime.Now;

                if (new EmailsTable().InsertOutgoing(_pkee, draft: true))
                    _draftTracker.MarkSaved(BuildDraftSnapshot(html));

                _mailToSend = EmailProcessor.EncryptionHelper(candidate);

                _draftSaveLock.Release();
                lockHeld = false;

                _windowParent?.Hide();
                MainWindow.Instance?.TitleMessage("   Sending, not done yet!   ");
                _sendemailtimer.Start();
            }
            catch (Exception ex)
            {
                _draftTracker.CancelSend();
                Logger.Instance.Error($"send failed from {_pkee?.from} to {_pkee?.to} subject {_pkee?.subject}: {ex.Message}");
                StartDraftAutosave();
                _windowParent?.Show();
            }
            finally
            {
                if (lockHeld)
                    _draftSaveLock.Release();
                Mouse.OverrideCursor = Cursors.Arrow;
            }
        }

        private void _SendEmailInBackground()
        {
            // automatic processing
            _sendemailtimer.Stop();

            if (_pkee == null || _mailToSend == null)
            {
                Logger.Instance.Error("why is pkee null in send?");
                _draftTracker.CancelSend();
                return;
            }

            bool success = MaleService.SendEmail(_mailToSend);

            if (success)
            {
                int sentRowId = _pkee.rowid;
                _pkee.date = DateTime.Now;
                new EmailsTable().InsertOutgoing(_pkee, draft: false);
                _pkee.sent = true;
                EmailListControl.Instance?.RemoveDraftFromList(sentRowId);
                EmailListControl.Instance?.AddSent(_pkee);
                MainWindow.Instance?.TitleMessageThreadSafe("Email sent", tooltip: false, timestamp: false);
                _draftTracker.MarkFinalized();

                Application.Current.Dispatcher.Invoke(() =>
                {
                    _windowParent?.CloseWithoutSavingDraft();
                });
            }
            else
            {
                _draftTracker.CancelSend();
                MainWindow.Instance?.TitleMessageThreadSafe("Failed to send — email kept in Drafts", tooltip: false, timestamp: false);

                Application.Current.Dispatcher.Invoke(() =>
                {
                    StartDraftAutosave();
                    _windowParent?.Show();
                    _windowParent?.Activate();
                });
            }
        }

        protected async void BookButtonClick(object sender, RoutedEventArgs e)
        {
            var isOpen = _emailTop._open;
            if (isOpen)
            {
                _open = false;

                _emailTop.BookButton.ToolTip = "   Read   ";
                _emailTop._open = false;
                _emailTop.RefreshBookImage();
                _emailTop.DeleteButton.Background = Brushes.White;
                await ExpandOrCollapseViewAsync(false);          // TODO clean up _emailTop show/hide stuff

                _emailTop.ViewClick(false);
            }
            else
            {
                _open = true;

                _emailTop.BookButton.ToolTip = "   Close   ";
                _emailTop._open = true;
                _emailTop.RefreshBookImage();
                _emailTop.DeleteButton.Background = Brushes.Transparent;
                _emailTop.ViewClick(true);
                await ExpandOrCollapseViewAsync(true);
            }
        }

        protected async void ViewButtonClickAsync(object sender, RoutedEventArgs e)
        {
            _open = true;
            _emailTop.ViewClick(true);
            _emailTop._open = true;
            _emailTop.BookButton.ToolTip = "   Close   ";
            _emailTop.RefreshBookImage();
            _emailTop.DeleteButton.Background = Brushes.Transparent;
            await ExpandOrCollapseViewAsync(true);
        }

        protected async void HideButtonClickAsync(object sender, RoutedEventArgs e)
        {
            _open = false;
            _emailTop._open = false;
            _emailTop.BookButton.ToolTip = "   Read   ";
            _emailTop.RefreshBookImage();
            _emailTop.ViewClick(false);
            _emailTop.DeleteButton.Background = Brushes.White;
            await ExpandOrCollapseViewAsync(false);
        }

        protected async void EditButtonClick(object sender, RoutedEventArgs e)
        {
            if (_listParent != null && _pkee != null &&
                string.Equals(_pkee.folder, EmailsTable.Drafts, StringComparison.OrdinalIgnoreCase))
            {
                if (_open)
                    HideButtonClickAsync(sender, e);
                _listParent.OpenDraft(_pkee);
                return;
            }

            _emailTop.Editing();
            _emailTop.BookButton.Visibility = Visibility.Hidden;
            await _CreateEditBrowserAsync(false);
        }

        protected async void SaveButtonClick(object sender, RoutedEventArgs e)
        {
            _emailTop.EndEditing();
            var html = await GetEditorContentHtml();
            if (html != _pkee.html)
            {
                _pkee.html = html;
                new EmailsTable().UpdateHtml(_pkee);
            }

            // TODO, this is better??? some of the clean up done by Editedhmtl2text is important
            //var text1 = await GetEditorContentText(); // this is the browser script returning text
            var text2 = _pkee.text = HATHelper.Html2Text(_pkee.html); // avoid this? has to do a bunch of 

            if (text2 != _pkee.text)
            {
                _pkee.text = text2;
                new EmailsTable().UpdateText(_pkee);
            }

            _CreateReadonlyBrowserAsync();
            _emailTop.BookButton.Visibility = Visibility.Visible;
        }

        protected async void CancelButtonClick(object sender, RoutedEventArgs e)
        {
            if (IsComposingOrReplying)
            {
                await SaveDraftOnCloseAsync();
            }

            _emailTop.EndEditing();
            _emailTop.BookButton.Visibility = Visibility.Visible;

            if (_listParent != null)
            {
                if (_emailTop._compose || this._emailTop._reply)
                    _listParent.EmailNotSent(this);
                _CreateReadonlyBrowserAsync();
            }

            if (_windowParent != null)
                _windowParent.CloseWithoutSavingDraft();
        }

        protected void DeleteButtonClick(object sender, RoutedEventArgs e)
        {
            if (Keyboard.Modifiers == ModifierKeys.Control)
                new DeleteThread(_pkee.received_by, _pkee.uid);

            _listParent.DeleteEmail(this, _pkee);
        }

        internal void SetEmail(PkeeMail mail)
        {
            _pkee = mail;
            _emailTop.SetupTop(mail);
        }

        internal void RefreshDraftListItem(PkeeMail updated)
        {
            if (_pkee == null || updated == null)
                return;

            _pkee.from = updated.from;
            _pkee.to = updated.to;
            _pkee.cc = updated.cc;
            _pkee.subject = updated.subject;
            _pkee.html = updated.html;
            _pkee.text = updated.text;
            _pkee.date = updated.date;
            _pkee.folder = updated.folder;
            _pkee.attachments = updated.attachments != null ? new List<string>(updated.attachments) : new List<string>();
            _emailTop.SetupTop(_pkee);

            if (_open && _bowser != null)
                _CreateReadonlyBrowserAsync();
            else
                _created = false;
        }

        internal async void ResumeDraft(PkeeMail draft)
        {
            if (draft == null)
            {
                Compose();
                return;
            }

            _pkee = new PkeeMail
            {
                rowid = draft.rowid,
                uid = draft.uid ?? string.Empty,
                from = draft.from ?? string.Empty,
                to = draft.to ?? string.Empty,
                cc = draft.cc ?? string.Empty,
                bcc = draft.bcc ?? string.Empty,
                subject = draft.subject ?? string.Empty,
                html = draft.html ?? string.Empty,
                text = draft.text ?? string.Empty,
                folder = EmailsTable.Drafts,
                date = draft.date == default ? DateTime.Now : draft.date,
                read = true
            };

            _attaches = new List<string>();
            if (draft.attachments != null)
            {
                foreach (string path in draft.attachments)
                {
                    if (!string.IsNullOrWhiteSpace(path) && File.Exists(path))
                        _attaches.Add(path);
                }
            }
            _pkee.attachments = new List<string>(_attaches);

            if (string.IsNullOrEmpty(_pkee.html) && !string.IsNullOrEmpty(_pkee.text))
                _pkee.html = Util.Text2Html(_pkee.text);

            if (!string.IsNullOrEmpty(_pkee.from))
                _emailTop.FromFrom(_pkee.from);
            else
                _pkee.from = _emailTop.From();

            _emailTop.subjectLabel.Visibility = Visibility.Visible;
            _emailTop._tbSubject.Height = _emailTop.tbToFromEmail.ActualHeight;
            _emailTop.lbDate.Content = _pkee.date.ToShortDateString() + " " + _pkee.date.ToShortTimeString();
            _emailTop.ComposeDraft(_pkee);
            _emailTop.fromPanel.Visibility = Visibility.Visible;
            edgeContainer.Visibility = Visibility.Visible;

            _draftTracker.BeginSession(new DraftSnapshot(
                _emailTop.From(),
                _emailTop.tbToFromEmail.Text,
                _emailTop.tbToCCEmail.Text,
                _pkee.subject,
                _pkee.html,
                _attaches));
            StartDraftAutosave();

            await _CreateEditBrowserAsync(true);
        }

        // could be Reply or Compose
        internal async Task<PkeeMail?> SaveOutgoingEmail(bool draft, bool cancel = false)
        {
            try
            {
                if (_pkee == null) // why is it null?
                    _pkee = new PkeeMail();
                _pkee.from = _emailTop.From();
                _pkee.subject = _emailTop._tbSubject.Text;
                _pkee.to = _emailTop._getTo(0, cancel);
                _pkee.cc = _emailTop._getTo(1, cancel);
                _pkee.bcc = _emailTop._getTo(2, cancel);
                _pkee.attachments = _attaches;

                //var quill = _emailTop._reply ? false : true;
                //quill = _emailTop._compose;

                string? content = await GetEditorContentHtml(); // TODO clean up the html

                _pkee.html = content != null ? content : string.Empty;

                // TODO why bother with text for outgoing?
                // string? txt = await GetEditorContentText();
                // _pkee.text = txt != null ? HATHelper.CleanText(txt) : string.Empty;
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("SaveOutgoingEmail() " + ex);
                return null;
            }

            new EmailsTable().InsertOutgoing(_pkee, draft);
            return _pkee;
        }

        internal async void Compose(PkeeMail reply = null!, bool forward = false, bool replyAll = false)
        {
            _pkee = new PkeeMail();
            var compose = reply == null;
            var quill = compose ? true : false; // feb 10
            quill = false;

            string horline = "<br><hr>"; // tinymce
            string matcher = Langwage.FreeAIPoweredEmail;
            string footer = $"Powered by <a href=\"https://GerrysApps.com\">myezinbox</a> - {matcher}";
            if (quill)
                // quill does not support <hr>!
                horline = "<br>____________________________________________________________________________________________________<br>";

            _emailTop.subjectLabel.Visibility = Visibility.Visible;
            _emailTop._tbSubject.Height = _emailTop.tbToFromEmail.ActualHeight; // ???  + 10;
            if (compose)
            {
                _pkee.subject = string.Empty;
                _pkee.html = $"{horline}{footer}";
            }
            else // reply
            {
                bool hasfooter = reply?.html.IndexOf(footer) > -1 || // string.Contains is UNRELIABLE!
                    (reply?.html.IndexOf("GerrysApps.com/HardMailAI") > -1 && reply.html.IndexOf(matcher) > -1);
                if (hasfooter)
                {
                    footer = string.Empty;
                    horline = string.Empty;
                }

                _pkee.from = _emailTop.FromFrom(reply.received_by);
                if (forward)
                {
                    _pkee.to = string.Empty;
                    _pkee.cc = string.Empty;
                }
                else if (replyAll)
                {
                    var (to, cc) = EmailUtil.BuildReplyAllRecipients(reply, _pkee.from, _emailTop.From());
                    _pkee.to = to;
                    _pkee.cc = cc;
                }
                else
                {
                    _pkee.to = EmailUtil.FormatAddressForCompose(reply.from);
                    _pkee.cc = string.Empty;
                }

                var pref = forward ? "fwd: " : "re: ";
                _pkee.subject = pref + reply.subject;

                _emailTop.SetupTop(_pkee, compose, forward);

                _pkee.html = reply.html;
                _pkee.text = reply.text;

                if (string.IsNullOrEmpty(_pkee.html) && !string.IsNullOrEmpty(_pkee.text))
                    _pkee.html = Util.Text2Html(reply.text);

                var sbody = _pkee.html.IndexOf("<body");

                bool footerattop = true; // june 9
                _pkee.html = _Indent(_pkee.html);
                if (sbody > -1)
                {
                    // has body
                    if (footerattop)
                        _pkee.html = Util.InsertAtTop($"<br><br>{footer}", _pkee.html);
                    else
                    {
                        _pkee.html = Util.InsertAtTop("<br>", _pkee.html);
                        _pkee.html = Util.InsertAtBottom($"{horline}{footer}", _pkee.html);
                    }
                }
                else
                {
                    if (footerattop)
                        _pkee.html = $"<br><br>{footer}{horline}{_pkee.html}"; // _pkee.html = $"<br>{html}{horline}{html}";
                    else
                        _pkee.html = $"<br>{_pkee.html}{horline}{footer}"; // _pkee.html = $"<br>{html}{horline}{html}";
                }
            } // end reply

            _pkee.date = DateTime.Now;
            if (string.IsNullOrEmpty(_pkee.from))
                _pkee.from = _emailTop.From();
            _emailTop.lbDate.Content = _pkee.date.ToShortDateString() + " " + _pkee.date.ToShortTimeString();
            _emailTop.Compose(reply, forward, replyAll, _pkee.to, _pkee.cc);
            _emailTop.fromPanel.Visibility = Visibility.Visible;
            _emailTop.tbToFromEmail.Focus(); //    TODO doesn't work
            edgeContainer.Visibility = Visibility.Visible; // before or after create?????????????????

            _draftTracker.BeginSession(new DraftSnapshot(
                _emailTop.From(),
                _emailTop.tbToFromEmail.Text,
                _emailTop.tbToCCEmail.Text,
                _pkee.subject,
                _pkee.html,
                _attaches));
            StartDraftAutosave();

            await _CreateEditBrowserAsync(compose);
        }

        // doesn't always work, but doesn't seem to cause any problems
        private string _Indent(string html)
        {
            string block = "<blockquote style=\"border:none;border-left:solid #cccccc 0.25em;padding:0 0 0 1em;margin:1em 0 1em 0.5em;\">";
            var sbody = html.IndexOf("<body");
            if (sbody < 0)
                return $"{block}{html}</blockquote>";
            html = Util.InsertAtTop(block, html);
            return Util.InsertAtBottom("</blockquote>", html);
        }

        // move to wv2 helper
        private void _Focus()
        {
            if (!_emailTop._compose)
                Application.Current.Dispatcher.Invoke(async () =>
                {
                    await Task.Delay(5);
                    _bowser.Focus();
                });
        }

        // not just for compose or reply anymore (what else is it for?)
        private async Task _CreateEditBrowserAsync(bool compose) // rename
        {
            if (Reggy.Kitties().Count < 1)
            {
                MessageBox.Show("Can't send an email without an email account", "Error: no email accounts defined");
                return;
            }

            // gerry            _emailTop.OpenBookButton.Visibility = Visibility.Hidden;
            edgeContainer.Visibility = Visibility.Visible;

            var quill = compose ? true : false;
            quill = false;

            string root;
            if (quill)
                root = $"{Util.WwwRoot()}/lib/quill/index.html";
            else
                root = $"{Util.WwwRoot()}/lib/tinymce/tinymce.html";

            if (_listParent != null)
            {
                double maxHeight = _listParent.ActualHeight - _emailTop.ActualHeight;
                //double newHeight = Math.Min(b owser.ActualHeight + 185, maxHeight);
                //b owser.Height = newHeight;
                WV2Helper.IncreaseHeight(_bowser, maxHeight);
            }

            _edit = true;

            /* should not happen
            if (b owser == null || b owser.CoreWebView2 == null)
            {
                Logger.Instance.Error("Create edit browser: b owser.CoreWebView2 is null");
            }
            else
            */

            // b owser.CoreWebView2.Navigate(root);
            if (_bowser == null)
            {
                await SimpleCreateBowserAsync();
            }
            WV2Helper.Navigate2(_bowser, root);
        }

        // SizeAndScrollReadOnlyBrowser();
        private async void _LoadContent4Editing()
        {
            var quill = _emailTop._compose;
            quill = false;
            string content = _pkee != null ? _pkee.html : "<div>no edit 4u!</div>";

            // REQUIRED:
            content = Util.CleanHtmlStrict(content); // required!

            if (_viewingText)
                if (_pkee.text != null && _pkee.text.Length > 0)
                {
                    content = _pkee.text;
                    content = content.Replace("\r\n", "<br>"); // need for next step
                    content = content.Replace("\n", "<br>"); // need for next step
                    content = Util.CleanExcessiveBreaks(content);
                }

            // var quill = compose ? true : false; // feb 10 Reggy.GetBoolValue("compose.quill") : Reggy.GetBoolValue("edit.quill");
            if (quill)
            {
                var tmp = $"insertHtml('{Util.EscapeSingleQuotes(content)}');";
                await _bowser.ExecuteScriptAsync(tmp);
            }

            bool loaded = await WV2Helper.SetContentAsync(_bowser, content);
            if (loaded && IsComposingOrReplying && !_draftTracker.IsFinalized)
            {
                string normalized = await WV2Helper.TryGetTinyContentAsync(_bowser);
                if (normalized != null)
                {
                    if (_pkee != null)
                        _pkee.html = normalized;
                    _draftTracker.MarkEditorLoaded(normalized);
                }
                StartDraftAutosave();
            }

            _Focus();
        }

        internal void MaybeInvokeAI()
        {
            if (string.IsNullOrEmpty(_pkee.html) && string.IsNullOrEmpty(_pkee.text))
                new EmailsTable().LoadHtmlAndText(_pkee);
            //if (!string.IsNullOrEmpty(_pkee.text))
            //    _emailTop._tbSubject.ToolTip = HATHelper.buildTooltip(_pkee.text);
            if (!string.IsNullOrEmpty(_pkee.text))
                _PossiblyInvokeAI();
        }

        private void _CreateReadonlyBrowserAsync()
        {
            try
            {
                _edit = false;
                edgeContainer.Visibility = Visibility.Visible;

                if (string.IsNullOrEmpty(_pkee.html))
                    new EmailsTable().LoadHtmlAndText(_pkee);
                if (string.IsNullOrEmpty(_pkee.html))
                {
                    _TextView();
                    return;
                }

                var filepath = HATHelper.Prepare4BrowserNavigate(_pkee);

                // b owser.CoreWebView2.Navigate(filepath);
                WV2Helper.Navigate2(_bowser, filepath);

                // Logger.Inf($"test, set readability to true");
                WV2Helper.ExecuteScript(_bowser, "document.body.readability = true;"); // wonder what does

                if (!_emailTop._compose)
                    _Focus();
            }
            catch (Exception ex)
            {
                Logger.Instance.Error($"problem viewing {_pkee.uid}, {ex.Message}");
                MessageBox.Show("Sorry, can you try that again", "Opps!");
            }
        }

        internal void OptimizeSizesSoon()
        {
            System.Timers.Timer siztimer = new System.Timers.Timer(200);
            siztimer.Elapsed += (sender, args) =>
            {
                siztimer.Stop();
                Dispatcher.Invoke(() => // run on the main UI thread
                {
                    ResizeBrowser();
                    if (!_emailTop._compose)
                        _Focus();
                });
            };
            siztimer.Start();
        }

        // TODO stop using temp path, put under hardmails www folder; clean up later
        private void _TextView()
        {
            // TODO when editing in text, need to simply the editor view a lot so they don't start adding color and 
            _LoadIntoWV2(Util.CleanExcessiveNewLines(_pkee.text), true);

            OptimizeSizesSoon();
            _Focus();

            _viewingText = true;
        }

        private void HtmlView()
        {
            _LoadIntoWV2(_pkee.html);
            _viewingText = false;
        }

        // this can be manually or automatically called (e.g. incoming email processed by AI automatically)
        // the ".txt" suffix is very important to get the browser to display the content properly
        private void _LoadIntoWV2(string content, bool text = false)
        {
            if (string.IsNullOrEmpty(content))
                return;

            if (string.IsNullOrEmpty(_pkee.html) && string.IsNullOrEmpty(_pkee.text))
                // browser content is not loaded or visible, so don't even try to update it
                return;

            var filepath = HATHelper.CreateHtmlDocument(_pkee.uid, content, text);
            WV2Helper.Navigate2(_bowser, filepath);
            _Focus();
        }

        internal async void ResizeBrowser()
        {
            // TODO for ffffs sakes don't do until/when email open... ???
            await Dispatcher.Invoke(async () =>
            {
                var scriptResult = await _bowser.CoreWebView2.ExecuteScriptAsync("document.body.scrollHeight.toString();");
                if (int.TryParse(scriptResult.Replace("\"", ""), out int height))
                {
                    //mothernt = height;

                    double targetheight = _TargetMaxHeight();
                    edgeContainer.Height = Math.Min(height, targetheight);

                    edgeContainer.MinHeight = Math.Min(targetheight, _listParent.ActualHeight / _MinDivider);
                    edgeContainer.MinHeight = Math.Max(edgeContainer.MinHeight, _listParent.ActualHeight / _MinDivider);
                    edgeContainer.MinHeight = Math.Max(edgeContainer.MinHeight, MinHeight);
                }
            });
        }

        private double _TargetMaxHeight()
        {
            double targetheight = _listParent.ActualHeight +
                _listParent.Padding.Top + _listParent.Padding.Bottom +
                _listParent.Margin.Top + _listParent.Margin.Bottom; // Height is NaN do not use

            // feb 13 not enough?
            targetheight += 5;
            double emailtop = _emailTop.ActualHeight + _emailTop.Padding.Top + _emailTop.Padding.Bottom + _emailTop.Margin.Top + _emailTop.Margin.Bottom;

            return targetheight - emailtop;
        }

        // the browser is only created when the user opens the email, so can't create the tooltip for the email body... 
        private void ExtractAndSaveText()
        {
            System.Timers.Timer timer = new System.Timers.Timer(999); // no hurry
            timer.Elapsed += async (sender, args) =>
            {
                timer.Stop();
                await Dispatcher.Invoke(async () =>
                {
                    string script = "document.body.innerText";
                    var text = await _bowser.ExecuteScriptAsync(script);
                    if (!string.IsNullOrEmpty(text))
                    {
                        _pkee.text = HATHelper.CleanText(text);
                        new EmailsTable().UpdateText(_pkee);
                        _emailTop._tbSubject.ToolTip = HATHelper.buildTooltip(text);
                        _PossiblyInvokeAI();
                    }
                });
            };
            timer.Start();
        }

        // automatic processing
        private void _PossiblyInvokeAI()
        {
            // maybe trigger AI processing now
            if (_pkee.text.Length < 128)
                return; // don't bother

            var ff = Reggy.GetStringValue("aifromfilter");
            var tf = Reggy.GetStringValue("aitofilter");

            // no filters = no automatic processing
            if (string.IsNullOrEmpty(ff) && string.IsNullOrEmpty(tf))
                return;

            var pff = _PassesFilter(ff, _pkee.from);
            var ptf = _PassesFilter(tf, _pkee.to);

            if (pff && ptf)
            {
                var age = Util.date2Unix(DateTime.Now) - Util.date2Unix(_pkee.date);
                if (age > 24 * 60 * 60)
                    return;
                Logger.Instance.Info($"Automatically invoke AI on {_pkee.subject}");
                new EmailProcessor().ProcessWithAI(_pkee, this);
            }
        }

        internal void AIDone(PkeeMail pkee, string results)
        {
            ProcessResults(pkee, results);
            HtmlView();
        }

        // TODO move to util or something
        // if there is no filter, it passes
        private bool _PassesFilter(string filter, string address)
        {
            if (string.IsNullOrEmpty(filter))
                return true;

            string[] filterParts = filter.Split(',');

            foreach (string part in filterParts)
            {
                string[] tokens = part.Trim().Split(' ');
                int currentIndex = 0;

                foreach (string token in tokens)
                {
                    currentIndex = address.IndexOf(token, currentIndex, StringComparison.OrdinalIgnoreCase);
                    if (currentIndex == -1)
                        break;
                    currentIndex += token.Length;
                }

                if (currentIndex != -1)
                    return true;
            }

            return false;
        }

        private void _SizeAndScrollReadOnlyBrowser()
        {
            System.Timers.Timer timer = new System.Timers.Timer(50);
            timer.Elapsed += async (sender, args) =>
            {
                timer.Stop();
                // run on the main UI thread
                await Dispatcher.Invoke(async () =>
                {
                    // TODO move the height related elsewhere?
                    var scriptResult = await _bowser.CoreWebView2.ExecuteScriptAsync("document.body.scrollHeight.toString();");
                    if (int.TryParse(scriptResult.Replace("\"", ""), out int height))
                    {
                        // TODO need to miss around with 
                        // TODO sanity checking for max, min

                        // is not called during an edit, except when it is(?)
                        var editing = _emailTop.IsCancelButtonVisible(); // if the Cancel button is there that means we are editing
                        var notediting = !editing;

                        //if (!_emailTop.IsCancelButtonVisible())
                        if (notediting)
                        {
                            double targetheight = _TargetMaxHeight();
                            edgeContainer.Height = Math.Min(height, targetheight);

                            var ecminheight = Math.Min(targetheight, _listParent.ActualHeight / _MinDivider);
                            ecminheight = Math.Max(ecminheight, _listParent.ActualHeight / _MinDivider);
                            ecminheight = Math.Max(ecminheight, MinHeight);
                            edgeContainer.MinHeight = ecminheight;

                            if (_pkee != null && _pkee.html != null)
                                if (edgeContainer.Height > _pkee.html.Length) // e.g. 1100 and 256     wtf does the number of characters have to do with anything????
                                    edgeContainer.Height = 256;
                        }

                        _listParent._scroll2Top(this);
                        if (string.IsNullOrEmpty(_pkee.text))
                        {
                            // TODO should be not be necessary any more   feb 17
                            string script = "document.body.innerText";
                            _pkee.text = await _bowser.ExecuteScriptAsync(script);
                            if (_pkee.text != null && _pkee.text.Length > 32)
                            {
                                // move to util, also clean up double quote newline at beginning and newline double quote at end            "\n and \n"
                                // also do in ohter place we get text
                                _pkee.text = HATHelper.CleanText(_pkee.text);
                                new EmailsTable().UpdateText(_pkee);
                            }
                        }
                    }
                });
            };
            timer.Start();
        }

        // TODO if we expand an email, there is no border inbetween the email and the next emailtop

        // only applies to ro only because compose does not get a 'close' button, not yet anyway
        public async Task ExpandOrCollapseViewAsync(bool expand)
        {
            if (_bowser == null)
            {
                await CreateBowserAsync();
            }
            if (expand)
            {
                if (string.IsNullOrEmpty(_pkee.html) && string.IsNullOrEmpty(_pkee.text))
                    new EmailsTable().LoadHtmlAndText(_pkee);

                _tooltip = _emailTop._tbSubject.ToolTip;
                _emailTop.Background = Brushes.Lavender;

                SolidColorBrush lightyellow = new SolidColorBrush(Color.FromRgb(255, 255, 240));
                _emailTop.Background = lightyellow;
                _emailTop._tbSubject.Background = Brushes.White;

                _emailTop._tbSubject.ToolTip = null;
                if (!EmailListControl._inbox)
                {
                    _emailTop.ReplyButton.Visibility =
                    _emailTop.AIButton.Visibility =
                        Visibility.Collapsed;

                    bool isDraft = _pkee != null &&
                        string.Equals(_pkee.folder, EmailsTable.Drafts, StringComparison.OrdinalIgnoreCase);
                    _emailTop.EditButton.Visibility = isDraft ? Visibility.Visible : Visibility.Collapsed;
                }

                if (!_created)
                {
                    // if the windows size has changed we need to recalculate the height we want for email window
                    _created = true;
                    _CreateReadonlyBrowserAsync();  // TODO big time side affect
                }
                else
                    _listParent._scroll2Top(this);

                edgeContainer.Visibility = Visibility.Visible;
                ResizeBrowser(); // jan 26

                if (_pkee.ai)
                    _emailTop.AIButton.Visibility = Visibility.Collapsed;
                if (!string.IsNullOrEmpty(_pkee.text) && _pkee.text.Length < 256)
                    _emailTop.AIButton.Visibility = Visibility.Collapsed;
            }
            else
            {
                edgeContainer.Visibility = Visibility.Collapsed;
                _emailTop.Background = Brushes.Transparent;
                _emailTop._tbSubject.Background = Brushes.Transparent;
                _emailTop._tbSubject.ToolTip = _tooltip;
            }

            if (expand)
                edgeBorder.BorderThickness = new Thickness(0, 1.0, 0, 1.2);
            else
                edgeBorder.BorderThickness = new Thickness(0, 0, 0, 0.2);
        }

        private async Task SimpleCreateBowserAsync()
        {
            /*
            _bowser = new WebView2();
            _bowser.VerticalAlignment = VerticalAlignment.Stretch;
            _bowser.HorizontalAlignment = HorizontalAlignment.Stretch;

            edgeContainer.Children.Add(_bowser);

            var myfolder = $"{Util.MyFolder()}/cache";
            var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: myfolder);
            
            await _bowser.EnsureCoreWebView2Async(environment);
            */
            await CreateBowserAsync();
        }

        // co-pilot wrote this
        // TODO not called write now, do I need it for text emails?
        private async void InjectCSSForScrolling()
        {
            if (_bowser != null && _bowser.CoreWebView2 != null)
            {
                string css = "body { overflow-x: auto; }";
                string script = $"var style = document.createElement('style'); style.innerHTML = `{css}`; document.head.appendChild(style);";
                await _bowser.CoreWebView2.ExecuteScriptAsync(script);
            }
        }

        private async Task CreateBowserAsync()
        {
            _bowser = new WebView2();
            _bowser.VerticalAlignment = VerticalAlignment.Stretch;
            _bowser.HorizontalAlignment = HorizontalAlignment.Stretch;

            edgeContainer.Children.Add(_bowser);

            var myfolder = $"{Util.MyFolder()}/cache";
            var environment = await CoreWebView2Environment.CreateAsync(userDataFolder: myfolder);

            if (_bowser != null)
            {
                await _bowser.EnsureCoreWebView2Async(environment);
                _bowser.CoreWebView2.NewWindowRequested += OnNewWindowRequested;
            }

            // process content on browser load (as in later)
            if (_bowser != null)
                _bowser.CoreWebView2.DOMContentLoaded += (sender, args) =>
                {
                    // a bunch of very different things might need to happen after the browser is loaded
                    // TODO browser is the best way to get the text(?) don't use that other thing?

                    var editing = _emailTop.IsCancelButtonVisible();
                    if (_emailTop._compose || this._emailTop._reply || _edit)
                    {
                        _LoadContent4Editing(); // TODO wrong flag?
                        _edit = false;
                        return;
                    }

                    var isOpen = _emailTop.BookButton.ToolTip.ToString().IndexOf("Close") > -1;
                    if (!isOpen)
                        return;

                    _SizeAndScrollReadOnlyBrowser();
                };

            Logger.Instance.Debug("injectcssforscrolling not called anymore...");

            _SetFont();
        }

        private async void OnNewWindowRequested(object sender, CoreWebView2NewWindowRequestedEventArgs e)
        {
            // Suppress the default popup — we'll open the URL in our own BrowserWindow
            e.Handled = true;
            var uri = e.Uri;

            try
            {
                var browserWindow = new BrowserWindow();
                browserWindow.Show();
                await browserWindow.InitializeAsync();
                browserWindow.NavigateTo(uri);
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("OnNewWindowRequested failed: " + ex.Message);
            }
        }

        // this is only for
        private async Task<string?> GetEditorContentText()
        {
            string script;
            script = "tinymce.activeEditor.getContent({ format: 'text' })";
            return await _bowser.ExecuteScriptAsync(script);
        }

        // https://github.com/boomanaiden154/quillgethtml
        private async Task<string?> GetEditorContentHtml()
        {
            return await WV2Helper.GetTinyContent(_bowser, _pkee);
        }

        // omg is where the goes
        protected void EmailControlKeyDown(object sender, KeyEventArgs e)
        {
            Key key = (e.Key == Key.System ? e.SystemKey : e.Key);

            if (Keyboard.Modifiers == ModifierKeys.Alt && !(_emailTop._compose || _emailTop._reply || _edit))
            {
                if (key == Key.Z)
                {
                    // alt-z picked up
                }
                if (key == Key.T)
                {
                    _TextView();
                }
                if (key == Key.H)
                {
                    HtmlView();
                }
            }

            if (e.Key == Key.A && Keyboard.Modifiers == ModifierKeys.Control)
            {
                // TODO don't do unless Composing
                OpenFileDialog openFileDialog = new OpenFileDialog();
                if (openFileDialog.ShowDialog() == true)
                {
                    string filePath = openFileDialog.FileName;
                    _attaches.Add(filePath);
                }
            }

            if (e.Key == Key.O && Keyboard.Modifiers == ModifierKeys.Control)
            {
                // what is my file again?
                WV2Helper.OpenWV2Window(_pkee, ActualHeight, this.ActualWidth);
                HideButtonClickAsync(null, null);
            }

            if (e.Key == Key.T && Keyboard.Modifiers == ModifierKeys.Control)
            {
            }
        }

        internal void FontSice(double fontsize)
        {
            _emailTop.FontSice(fontsize);
        }

        internal void _SetFont()
        {
            var fontsize = Reggy.GetDoubleValue("fontsize");
            if (fontsize == 0 || fontsize < 8 || fontsize > 22)
                return;
            _emailTop.FontSice(fontsize);
        }
    }
}
