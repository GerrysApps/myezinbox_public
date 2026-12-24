using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Input;
using System.Windows.Threading;
using System.Diagnostics;
using System.ComponentModel;
#nullable disable

namespace HardMail
{
    public partial class EmailTop : UserControl
    {
        internal bool _compose = false;
        internal bool _reply = false;
        PkeeMail _pkeeBean = null;

        internal Action LabelApplied;
        internal Action OpenDraftRequested;

        internal bool _open;
        private bool _aiBusy;
        private bool _aiFlashColor;
        private readonly DispatcherTimer _aiFlashTimer;

        //____________________________________________________________________________________
        public EmailTop()
        {
            InitializeComponent();
            _aiFlashTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            _aiFlashTimer.Tick += AIFlashTick;
            Loaded += (_, _) =>
            {
                RefreshBookImage();
                RefreshRobotImage();
            };
            SizeChanged += (_, _) => UpdateComposeAddressWidths();
            Unloaded += (_, _) => SetAIBusy(false);
            PreviewMouseLeftButtonDown += EmailTopPreviewMouseLeftButtonDown;
            LabelButton.ContextMenuOpening += (_, _) => PopulateLabelContextMenu(LabelContextMenu);
            LabelContextMenu.Closed += (_, _) =>
            {
                if (!IsMouseOver)
                    MyMouseLeave(this, null);
            };
            fromPanel.Visibility =
            lbTo.Visibility =
            subjectLabel.Visibility = Visibility.Collapsed;
            AIFlag.Visibility = Visibility.Collapsed;
            BookButton.Visibility = Visibility.Hidden;

            if (Util.InDebugMode())
            {
                //Background = Brushes.LightBlue;
                //mostButNotAllofTop.Background = Brushes.Orange;
                //cmdStack.Background = Brushes.LightYellow;
            }

            LabelButton.Visibility =
            DeleteButton.Visibility = Visibility.Hidden; // never collapse viewbutton or deletebutton!, except sometimes???

            ccStack.Visibility =
            SendButton.Visibility =
            ReplyButton.Visibility =
            AIButton.Visibility =
            EditButton.Visibility =
            SaveButton.Visibility =
            CancelButton.Visibility =
                Visibility.Collapsed;

            // keep cause it's weird, does nothing
            // public static RoutedCommand DelCommand = new RoutedCommand();
            // DelCommand.InputGestures.Add(new KeyGesture(Key.D, ModifierKeys.Control));

            ReReadKitties(false);
        }

        // TODO need to re-read if settings change; beware default email being deleted
        internal void ReReadKitties(bool reread)
        {
            List<Kitty> kitties = Reggy.Kitties();
            List<Mailbox> items = new List<Mailbox>();
            foreach (Kitty kitt in kitties)
                items.Add(new Mailbox() { Name = kitt.email });

            FromComboBox.ItemsSource = items; // this is only used for compose
            FromComboBox.SelectedIndex = 0;
        }

        protected void MyMouseEnter(object sender, MouseEventArgs e)
        {
            bool editing = SaveButton.Visibility == Visibility.Visible || CancelButton.Visibility == Visibility.Visible;
            if (_compose || editing || _reply)
                return;

            if (!editing && !_compose && !_reply)
            {
                LabelButton.Visibility = Visibility.Visible;
                DeleteButton.Visibility = Visibility.Visible;
            }

            BookButton.Visibility = Visibility.Visible;

            // Change subject to purple on hover (unless it's flagged Crimson/Red)
            if (_tbSubject.Foreground != Brushes.Crimson && _tbSubject.Foreground != Brushes.Red)
                _tbSubject.Foreground = Brushes.Purple;
        }

        // this method is for hiding and showing the Open/Close, Label, and Delete buttons ONLY! and the delete button needs to be handled for the whole widget
        protected void MyMouseLeave(object sender, MouseEventArgs e)
        {
            bool editing = SaveButton.Visibility == Visibility.Visible;
            if (_compose || _reply || editing) // TODO allow close of edit???
            {
                // remember, either view button or hide button is collapsed and the other hidden
                return;
            }

            if (LabelContextMenu != null && LabelContextMenu.IsOpen)
            {
                return;
            }

            BookButton.Visibility = Visibility.Visible;

            if (_open)
            {
            }
            else
            {
                BookButton.Visibility = Visibility.Hidden;
                LabelButton.Visibility = Visibility.Hidden;
                DeleteButton.Visibility = Visibility.Hidden;
            }

            // Restore subject color (unless it's flagged Crimson/Red)
            if (_tbSubject.Foreground != Brushes.Crimson && _tbSubject.Foreground != Brushes.Red)
                _tbSubject.Foreground = Brushes.Black;
        }

        // keep this because it's so ffffing weird        actually it doesn't seem to work anymore anyway...
        protected void DeleteCommandExecuted(object sender, ExecutedRoutedEventArgs e)
        {
            System.Diagnostics.Debug.WriteLine("double click does nothing");
        }

        internal void SetupTop(PkeeMail mail, bool compose = false, bool forward = false)
        {
            var pooper = DesignerProperties.GetIsInDesignMode(this);
            if (pooper)
                return;

            _pkeeBean = mail;

            _tbSubject.Text = mail.subject;
            if (mail.highlight)
                _tbSubject.Foreground = Brushes.Red;

            lbDate.Content = mail.date.ToShortDateString() + " " + mail.date.ToString("hh:mm tt");

            string spaces = "   ";
            string attaches = string.Empty;
            for (int i = 0; i < mail.attachments.Count; i++)
                if (mail.attachments[i] != null && mail.attachments[i].Length > 0)
                    attaches += $"\n{spaces}Attachment: {mail.attachments[i]}";

            if (!mail.sent)
            {
                if (forward)
                {
                }
                else if (compose)
                {
                    tbToFromEmail.ToolTip = null; // $"From: {address}\nTo: {mail.to}{attaches}"; // TODO add cc if there is content
                }
                else
                {
                    string name;
                    string address;
                    string from = $"{spaces}From: {mail.from}";
                    Util.getNameEmail(mail.from, out address, out name);

                    // guess how much space for "from"
                    double maxchars = MainWindow.Instance.ActualWidth / 8;
                    int maxto = (int)maxchars / 5;
                    if (maxto > 100)
                        maxto = 52;
                    if (maxto < 32)
                        maxto = 32;

                    // june 10
                    if (name == null || name.Length == 0)
                        tbToFromEmail.Text = Truncate($"{mail.from}", maxto); //  32);
                    else
                        tbToFromEmail.Text = Truncate($"{name}", maxto); //  32);
                    if (attaches.Length > 0)
                        tbToFromEmail.Text = Truncate(tbToFromEmail.Text, maxto - 2) + " 🔗️";

                    if (mail.folder.Equals(EmailsTable.Sent))
                    {
                        tbToFromEmail.Text = Truncate($"{mail.to}", maxto); //  32);
                        // TODO attachments?
                    }
                    else if (string.Equals(mail.folder, EmailsTable.Drafts, StringComparison.OrdinalIgnoreCase))
                    {
                        string displayTo = string.IsNullOrWhiteSpace(mail.to) ? "(No recipient)" : mail.to;
                        tbToFromEmail.Text = Truncate(displayTo, maxto);
                        if (attaches.Length > 0)
                            tbToFromEmail.Text = Truncate(tbToFromEmail.Text, maxto - 2) + " 🔗️";
                        EditButton.ToolTip = "   Continue Editing Draft   ";
                    }

                    if (mail.ai)
                        SetAIProcessed(false);

                    // don't need mail.to and received by if they are the same
                    var to = EmailUtil.Strip(mail.to);
                    var rb = EmailUtil.Strip(mail.received_by);
                    if (string.IsNullOrEmpty(to))
                    {
                        to = rb;
                        rb = string.Empty;
                    }

                    string tip;
                    if (string.IsNullOrEmpty(to) && string.IsNullOrEmpty(rb))
                        tip = string.Empty; // Sent
                    else if (string.IsNullOrEmpty(to))
                        tip = $"{spaces}Received by: {rb}\n";
                    else if (string.IsNullOrEmpty(rb))
                        tip = $"{spaces}To: {to}\n";
                    else if (EmailUtil.Strip(mail.to).Equals(EmailUtil.Strip(mail.received_by)))
                        tip = $"{spaces}To: {mail.to}\n";
                    else
                        tip = $"{spaces}To: {mail.to}\n{spaces}Received by: {mail.received_by}\n";

                    if (!string.IsNullOrEmpty(mail.cc))
                        tip += $"{spaces}Cc: {mail.cc}\n";

                    string draftHint = string.Equals(mail.folder, EmailsTable.Drafts, StringComparison.OrdinalIgnoreCase)
                        ? $"{spaces}Double-click to continue editing draft\n"
                        : string.Empty;

                    tbToFromEmail.ToolTip = $"{draftHint}{tip}{from}{attaches}{spaces}";


                    if (mail.text.StartsWith("<!doctype") || mail.text.StartsWith("<html"))
                    {
                    }
                    else if (!string.IsNullOrEmpty(mail.text))
                    {
                        //_tbSubject.ToolTip = HATHelper.buildTooltip(mail.text);
                        tbToFromEmail.ToolTip = $"{draftHint}{tip}{from}{attaches}{spaces}\n\n{HATHelper.buildTooltip(mail.text)}";
                    }
                    else
                    {
                        // _tbSubject.ToolTip = "   Sorry, failed to extract text from email for peek display... will be fixed in a future version";
                        // TODO why does Alt-h always work? because it uses webview2 to get the text! use a hidden window to get the text
                        // see comment: now that we have a browser, if there is no text version of the email ask the browser for it
                    }
                }

            }
            else // Sent folder
            {
                string name;
                string address;
                Util.getNameEmail(mail.to, out address, out name);
                tbToFromEmail.Text = Truncate(mail.to, 32); // _newTextbox(address); // TODO ffff now it can be really long...
                string ccTip = string.IsNullOrEmpty(mail.cc) ? string.Empty : $"\n{spaces}Cc: {mail.cc}";
                tbToFromEmail.ToolTip = $"{spaces}To: {mail.to}{ccTip}\n{spaces}From: {mail.from}{attaches}{spaces}";
            }

            if (!mail.read && !mail.sent)
            {
                _tbSubject.FontWeight = FontWeights.SemiBold;
                tbToFromEmail.FontWeight = FontWeights.SemiBold;
                tbToCCEmail.FontWeight = FontWeights.SemiBold;
            }
            else
            {
                _tbSubject.FontWeight = FontWeights.Regular;
                tbToFromEmail.FontWeight = FontWeights.Regular;
                tbToCCEmail.FontWeight = FontWeights.Regular;
            }
        }

        private string Truncate(string text, int max)
        {
            if (text == null)
                return string.Empty;
            if (text.Length < max)
                return text;
            return text.Substring(0, max - 3) + "...";
        }

        private string _parseOut(string str, string sep)
        {
            int i = str.IndexOf(sep);
            if (i < 0)
                return str;
            if (sep == "<")
                sep = ">";
            int j = str.IndexOf(sep, i + 1);
            if (j < 0)
                return str;
            return str.Substring(i + 1, j - i - 1);
        }

        internal void Compose(PkeeMail reply, bool forward = false, bool replyAll = false, string replyTo = null, string replyCc = null)
        {
            _compose = reply == null;
            _reply = !_compose;

            if (_reply)
            {
                this._pkeeBean = reply;
                this._pkeeBean.read = true;
            }

            lbTo.Content = "To:"; // why do I need extra spaces TODO
            lbTo.Visibility = Visibility.Visible;
            SendButton.Visibility = Visibility.Visible;

            // feb 5
            LabelButton.Visibility = DeleteButton.Visibility = Visibility.Collapsed; // .Visible;
            CancelButton.Visibility = Visibility.Visible;

            EditButton.Visibility
                = Visibility.Collapsed; // this is for incoming email only right now, and only after View is selected TODO

            AIButton.Visibility = Visibility.Visible;

            ccStack.Visibility = System.Windows.Visibility.Visible;

            _tbSubject.ToolTip = null;
            tbToFromEmail.ToolTip = "   Add a comma between addresses   ";

            if (!_reply)
                Abunchofworktosizethesubjecttextbox();

            tbToCCEmail.IsReadOnly =
            tbToFromEmail.IsReadOnly = false;

            // aug 14 ffffing _tbSubject.Margin = new Thickness(2, 4, 0, 0);

            if (reply != null)
            {
                if (forward)
                {
                    tbToFromEmail.Text = string.Empty;
                    tbToCCEmail.Text = string.Empty;
                }
                else if (replyAll)
                {
                    tbToFromEmail.Text = replyTo ?? string.Empty;
                    tbToCCEmail.Text = replyCc ?? string.Empty;
                }
                else
                {
                    tbToFromEmail.Text = replyTo ?? reply.from;
                    tbToCCEmail.Text = string.Empty;
                }
            }

            UpdateComposeAddressWidths();

            tbToCCEmail.BorderThickness =
            tbToFromEmail.BorderThickness =
            _tbSubject.BorderThickness = new Thickness(0.2); // now the ffffing margin is off!
        }

        internal void ComposeDraft(PkeeMail draft)
        {
            _compose = true;
            _reply = false;
            _pkeeBean = draft;

            lbTo.Content = "To:";
            lbTo.Visibility = Visibility.Visible;
            SendButton.Visibility = Visibility.Visible;

            LabelButton.Visibility = DeleteButton.Visibility = Visibility.Collapsed;
            CancelButton.Visibility = Visibility.Visible;
            EditButton.Visibility = Visibility.Collapsed;
            AIButton.Visibility = Visibility.Visible;
            ccStack.Visibility = Visibility.Visible;

            _tbSubject.ToolTip = null;
            tbToFromEmail.ToolTip = "   Add a comma between addresses   ";

            tbToCCEmail.IsReadOnly =
            tbToFromEmail.IsReadOnly = false;

            tbToFromEmail.Text = draft?.to ?? string.Empty;
            tbToCCEmail.Text = draft?.cc ?? string.Empty;
            _tbSubject.Text = draft?.subject ?? string.Empty;

            UpdateComposeAddressWidths();

            tbToCCEmail.BorderThickness =
            tbToFromEmail.BorderThickness =
            _tbSubject.BorderThickness = new Thickness(0.2);
        }

        private void UpdateComposeAddressWidths()
        {
            if ((!_compose && !_reply) || ActualWidth <= 0)
                return;
            tbToFromEmail.MaxWidth = Math.Max(150, ActualWidth * 0.25);
            tbToCCEmail.MaxWidth = Math.Max(120, ActualWidth * 0.20);
        }

        private void Abunchofworktosizethesubjecttextbox()
        {
            var bigblank = @" 
                                                                                                                                                                                                        
                                            ";

            _tbSubject.Text += bigblank;

            System.Timers.Timer timer = new System.Timers.Timer(100);
            timer.Elapsed += async (sender, args) =>
            {
                timer.Stop();

                // run on the main UI thread
                await Dispatcher.Invoke(async () =>
                {
                    // may 12                    _tbSubject.W idth = _tbSubject.ActualW idth;
                    _tbSubject.Text = _tbSubject.Text.Trim();
                });
            };
            timer.Start();
        }


        private string[] String2Array(string content)
        {
            int comma = content.IndexOf(',');
            if (comma > 0)
                return content.Split(',');
            int semi = content.IndexOf(';');
            if (semi > 0)
                return content.Split(';');

            var results = new string[1];
            results[0] = content;
            return results;
        }

        // TODO don't check here?, check somewhere else
        internal string _getTo(int whichlist, bool cancel)
        {
            if (whichlist != 0 && whichlist != 1)
                return string.Empty;

            var emails = EmailUtil.SplitAddressEntries(whichlist == 0 ? this.tbToFromEmail.Text : this.tbToCCEmail.Text);

            string list = string.Empty;
            for (int i = 0; i < emails.Count; i++)
            {
                if (string.IsNullOrWhiteSpace(emails[i]))
                    continue;
                object obj = EmailUtil.FixEmail(emails[i].Trim());
                if (obj == null)
                {
                    if (!cancel)
                        MessageBox.Show($"Problem with email \"{emails[i].ToLower().Trim()}\", ignoring");
                    // TODO need this to fail 
                    continue;
                }
                if (list.Length > 0)
                    list += ",";
                list += obj;
            }
            return list;
        }


        // return true for show, false for hide
        internal bool ViewClick(bool view)
        {
            if (view)
            {
                EditButton.Visibility =
                ReplyButton.Visibility =
                AIButton.Visibility =
                LabelButton.Visibility =
                DeleteButton.Visibility = Visibility.Visible;

                if (_pkeeBean != null && !_pkeeBean.read)
                {
                    _tbSubject.FontWeight = FontWeights.Regular;
                    tbToFromEmail.FontWeight = FontWeights.Regular;
                    tbToCCEmail.FontWeight = FontWeights.Regular;
                    _pkeeBean.read = true;
                    new EmailsTable().MarkRead(_pkeeBean.rowid);
                }

                AIFlag.Visibility = Visibility.Collapsed;
                return true;
            }
            else
            {
                EditButton.Visibility =
                ReplyButton.Visibility =
                AIButton.Visibility
                    = Visibility.Collapsed;
                LabelButton.Visibility =
                DeleteButton.Visibility = Visibility.Hidden;
                if (_pkeeBean.ai)
                    AIFlag.Visibility = Visibility.Visible;
                return false;
            }
        }

        internal double _toWidth()
        {
            double d = 52;
            tbToFromEmail.Measure(new Size(Double.PositiveInfinity, Double.PositiveInfinity));
            if (tbToFromEmail.DesiredSize.Width > d)
                d = tbToFromEmail.DesiredSize.Width;
            return d; // 128; // _toWidth(toStackList.Children);
        }

        internal double _ccWidth()
        {
            double d = 52;
            tbToCCEmail.Measure(new Size(Double.PositiveInfinity, Double.PositiveInfinity));
            if (tbToCCEmail.DesiredSize.Width > d)
                d = tbToCCEmail.DesiredSize.Width;
            return d; // 128; // _toWidth(toStackList.Children);
        }

        internal void Editing()
        {
            SaveButton.Visibility =
            CancelButton.Visibility =
                Visibility.Visible;
            ReplyButton.Visibility =
            EditButton.Visibility =
            LabelButton.Visibility =
            DeleteButton.Visibility =
                Visibility.Collapsed;
            AIFlag.Visibility = Visibility.Collapsed;
            // AIButton.Visibility = Visibility.Visible;
        }

        internal bool IsCancelButtonVisible()
        {
            return CancelButton.Visibility == Visibility.Visible;
        }

        internal void EndEditing()
        {
            SaveButton.Visibility =
            CancelButton.Visibility =
                Visibility.Collapsed;

            ReplyButton.Visibility =
            AIButton.Visibility =
            LabelButton.Visibility =
            EditButton.Visibility =
            DeleteButton.Visibility =
                Visibility.Visible;
        }

        public void BookButtonEnter(object sender, MouseEventArgs e)
        {
            RefreshBookImage(true);
        }
        public void BookButtonLeave(object sender, MouseEventArgs e)
        {
            RefreshBookImage(false);
        }
        public void ButtonMouseEnter(object sender, MouseEventArgs e)
        {
            SwapMouseImage(sender as Button, true);
        }

        public void ButtonMouseLeave(object sender, MouseEventArgs e)
        {
            SwapMouseImage(sender as Button, false);
        }

        internal void RefreshBookImage()
        {
            RefreshBookImage(BookButton.IsMouseOver);
        }

        private void RefreshBookImage(bool hover)
        {
            bookimage.Source = IconImages.Get(_open != hover
                ? "images/_book.opens.png"
                : "images/_book.closes.png");
        }

        private void SwapMouseImage(Button button, bool color)
        {
            if (button == BookButton)
            {
                RefreshBookImage(color);
                return;
            }

            /* don't have icons yet
            if (button == AIButton)
            {
                RefreshRobotImage(color);
                return;
            }

            var (image, name) = button?.Name switch
            {
                "DeleteButton" => (trashimage, "_trash"),
                "CancelButton" => (cancelimage, "_cancel"),
                "SaveButton" => (saveimage, "_save"),
                "ReplyButton" => (replyimage, "_reply"),
                "EditButton" => (editransimage, "_edit"),
                "SendButton" => (sendimage, "_send"),
                _ => ((Image)null, null)
            };

            if (image != null)
                image.Source = IconImages.Get($"images/{name}{(color ? ".color" : "")}.png");
            */
        }

        internal void SetAIBusy(bool busy)
        {
            _aiFlashTimer.Stop();
            _aiBusy = busy;
            _aiFlashColor = false;
            RefreshRobotImage();
            if (busy)
                _aiFlashTimer.Start();
        }

        private void AIFlashTick(object sender, EventArgs e)
        {
            _aiFlashColor = !_aiFlashColor;
            RefreshRobotImage();
        }

        private void RefreshRobotImage(bool? hover = null)
        {
            bool color = _aiBusy ? _aiFlashColor : hover ?? AIButton.IsMouseOver;
            robotimage.Source = IconImages.Get(color ? "images/_robot.color.png" : "images/_robot.png");
        }

        internal string From()
        {
            if (FromComboBox.SelectedItem != null)
                return (FromComboBox.SelectedItem as Mailbox).Name;
            foreach (var kd in FromComboBox.ItemsSource)
                return (kd as Mailbox).Name;
            return string.Empty;
        }

        // isn't this the same as SetFrom
        internal string FromFrom(string from)
        {
            if (string.IsNullOrEmpty(from) || FromComboBox.ItemsSource == null)
                return From();
            foreach (Mailbox item in FromComboBox.ItemsSource)
            {
                if (item.Name.ToLower().Equals(from.ToLower()))
                {
                    FromComboBox.SelectedItem = item;
                    break;
                }
            }
            return from;
        }

        internal void SetFrom(string addr)
        {
            for (int i = 0; i < FromComboBox.Items.Count; i++)
            {
                var emailspec = FromComboBox.Items[i] as Mailbox;
                if (emailspec.Name.Equals(addr))
                {
                    FromComboBox.SelectedIndex = i;
                    break;
                }
            }
        }

        internal void SetAIProcessed(bool highlight)
        {
            if (highlight)
                AIFlag.Foreground = Brushes.DeepSkyBlue;
            AIFlag.Visibility = Visibility.Visible;
        }

        internal void FontSice(double fontsize)
        {
            this.FontSize =
                _tbSubject.FontSize =
                tbToFromEmail.FontSize =
                fontsize;
            lbDate.FontSize = _tbSubject.FontSize - 1;
        }

        private bool IsDraftListItem =>
            !_compose &&
            !_reply &&
            _pkeeBean != null &&
            string.Equals(_pkeeBean.folder, EmailsTable.Drafts, StringComparison.OrdinalIgnoreCase);

        private static bool IsInsideButton(DependencyObject source)
        {
            var current = source;
            while (current != null)
            {
                if (current is Button)
                    return true;
                if (current is Visual || current is System.Windows.Media.Media3D.Visual3D)
                    current = VisualTreeHelper.GetParent(current);
                else
                    current = LogicalTreeHelper.GetParent(current);
            }
            return false;
        }

        private void EmailTopPreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount != 2 || !IsDraftListItem)
                return;
            if (IsInsideButton(e.OriginalSource as DependencyObject))
                return;

            OpenDraftRequested?.Invoke();
            e.Handled = true;
        }

        internal void tbSubjectMouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            if (IsDraftListItem)
            {
                OpenDraftRequested?.Invoke();
                e.Handled = true;
                return;
            }

            if (_tbSubject.Foreground == Brushes.Crimson)
            {
                _pkeeBean.highlight = false;
                _tbSubject.Foreground = Brushes.Black;
                new EmailsTable().UpdateHighlight(_pkeeBean);
            }
            else
            {
                _tbSubject.Foreground = Brushes.Crimson;
                _pkeeBean.highlight = true;
                new EmailsTable().UpdateHighlight(_pkeeBean);
            }
            _tbSubject.SelectionLength = 0;
            _tbSubject.SelectionStart = 0;
            e.Handled = true;
        }

        protected void LabelButtonClick(object sender, RoutedEventArgs e)
        {
            var btn = sender as Button;
            if (btn != null)
            {
                PopulateLabelContextMenu(btn.ContextMenu);
                btn.ContextMenu.PlacementTarget = btn;
                btn.ContextMenu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
                btn.ContextMenu.IsOpen = true;
            }
        }

        private void PopulateLabelContextMenu(ContextMenu menu)
        {
            if (menu == null) return;
            menu.Items.Clear();

            if (_pkeeBean == null)
            {
                var emptyItem = new MenuItem { Header = "No email selected", IsEnabled = false };
                menu.Items.Add(emptyItem);
                return;
            }

            // Standard labels
            var standardLabels = new List<string> { EmailsTable.Inbox, EmailsTable.Spam };
            
            // Custom labels
            string labelsStr = Reggy.GetStringValue("labels") ?? "";
            var rawCustomLabels = labelsStr.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            var sortedCustomLabels = new List<string>();
            foreach (var label in rawCustomLabels)
            {
                var trimmed = label.Trim();
                if (!string.IsNullOrEmpty(trimmed) &&
                    !string.Equals(trimmed, EmailsTable.Deleted, StringComparison.OrdinalIgnoreCase))
                {
                    bool exists = false;
                    foreach (var l in standardLabels)
                    {
                        if (string.Equals(l, trimmed, StringComparison.OrdinalIgnoreCase))
                        {
                            exists = true;
                            break;
                        }
                    }
                    if (!exists)
                    {
                        foreach (var l in sortedCustomLabels)
                        {
                            if (string.Equals(l, trimmed, StringComparison.OrdinalIgnoreCase))
                            {
                                exists = true;
                                break;
                            }
                        }
                    }
                    if (!exists)
                    {
                        sortedCustomLabels.Add(trimmed);
                    }
                }
            }
            sortedCustomLabels.Sort(StringComparer.CurrentCultureIgnoreCase);

            var allLabels = new List<string>(standardLabels);
            allLabels.AddRange(sortedCustomLabels);

            string displayFolder = _pkeeBean.folder;

            foreach (var label in allLabels)
            {
                var menuItem = new MenuItem
                {
                    Header = label,
                    IsCheckable = true,
                    IsChecked = string.Equals(displayFolder, label, StringComparison.OrdinalIgnoreCase)
                };
                menuItem.Click += (sender, args) =>
                {
                    string targetFolder = menuItem.IsChecked ? label : EmailsTable.Inbox;
                    new EmailsTable().UpdateFolder(_pkeeBean, targetFolder);
                    LabelApplied?.Invoke();
                };
                menu.Items.Add(menuItem);
            }
        }

    }
}
