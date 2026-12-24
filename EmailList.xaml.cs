using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

#nullable disable
namespace HardMail
{
    // https://html-agility-pack.net - this can be used to convert html to rich text
    public partial class EmailListControl : UserControl
    {
        public static string _copyright = "Copyright (c) 2023 - 2025 GerrysApps.com All rights reserved";

        internal static bool _inbox = true; // if not inbox then disable Reply, Edit, AI    TODO just get the selected folder
        private System.Timers.Timer wsiztimer = new System.Timers.Timer(50);
        private System.Timers.Timer _sizTimer = new System.Timers.Timer(200);

        internal static EmailListControl Instance;

        public EmailListControl()
        {
            Instance = this;


            InitializeComponent();
            Logger.Instance.Info("Email List initialization...");

            if (Util.InDebugMode())
            {
                // this.Background = Brushes.LightGray;
            }

            // do this asap as they might resize right away(?)
            wsiztimer.Elapsed += async (sender, args) =>
            {
                // run on the main UI thread
                await Dispatcher.Invoke(async () =>
                {
                    wsiztimer.Stop();
                    OptimizeSizes();
                });
            };

            // debounced timer for OptimizeSizesSoon - coalesces rapid calls into one
            _sizTimer.Elapsed += (sender, args) =>
            {
                _sizTimer.Stop();
                Dispatcher.Invoke(() =>
                {
                    OptimizeSizes();
                });
            };
        }

        protected void EmailListControlLoaded(object sender, System.Windows.RoutedEventArgs e)
        {
            InitFilter();


            var addresses = Reggy.Kitties();
            if (addresses.Count == 0)
            {
            }

            filtercontrol.Visibility = System.Windows.Visibility.Collapsed;
            filtercontrol.HorizontalAlignment = System.Windows.HorizontalAlignment.Stretch;
            filtercontrol.HorizontalContentAlignment = System.Windows.HorizontalAlignment.Stretch;


            if (addresses.Count > 0)
            {
                Logger.Instance.Info("Load emails...");
                Logger.Instance.Info("Loaded emails.");

                /*

I don't know but because the program icon is up a timer helps here???????????

                System.Timers.Timer timer = new System.Timers.Timer(99); // it's actually kinda cool for it not to be too fast...
                timer.Elapsed += (sender, args) =>
                {
                    timer.Stop();
// march 20
                    Dispatcher.Invoke(() => // invoke on main thread
                    {
                       this.LoadEmailsFromDbAtStartup(addresses);
                       MainWindow.Instance.S howInTaskbar = true;
                    });


                        // this.FadeIn(true);
                        // this.fadetimer.Interval = 50;
                        // this.Opacity = 0.5;
// ffffffffffffffuuuuuuuccccckkkkkk                        this.fadetimer.Start();
                };
                timer.Start();
                */


                this.LoadEmailsFromDbAtStartup(addresses);
                // may 25                       MainWindow.Instance.ShowInTaskbar = true;

                fadetimer = new System.Timers.Timer(50);
                this.fadetimer.Elapsed += (sender, args) =>
                {
                    FadeIn(false);
                };
                fadetimer.Start();

                // april 27
            }
            else
            {
                // TODO fire off help?

                // open the settings window and display where user enters their email address
                var sw = new SettingsWindow();
                sw.Show();
                sw.OpenMyEmailAddress();
                // may 25                MainWindow.Instance.ShowInTaskbar = true;
            }

            new EmailsTable().DeleteOldDeleted();
        }

        private System.Timers.Timer fadetimer;
        private float incr = 0.05f;
        private async void FadeIn(bool start = false)
        {
            try
            {
                // run on the main UI thread

                await Dispatcher.Invoke(async () =>
                {


                    if (this.Opacity < 1.0 - incr)
                        this.Opacity += incr;
                    else
                    {
                        fadetimer.Stop();
                        this.Opacity = 1.0;
                    }
                });

            }
            catch (Exception ex)
            {
            }
        }

        internal void Switch2Box(string mailbox)
        {
            for (int i = _emailStack.Children.Count - 1; i >= 0 && i < _emailStack.Children.Count; i--)
            {
                var child = _emailStack.Children[i];
                if (child.GetType() != typeof(EmailView))
                    continue;
                _emailStack.Children.RemoveAt(i);
            }

            var start = filtercontrol._dpFrom.SelectedDate;
            List<PkeeMail> rows = new EmailsTable().GetAllEmails(start, filtercontrol._dbTo.SelectedDate, mailbox);

            for (int i = 0; i < rows.Count; i++)
                AddEmail2List(rows[i], false, mailbox: mailbox);

            MainWindow.Instance.InitFonts();
            OptimizeSizes();
            OptimizeSizesSoon();
        }

        internal void LoadEmailsFromDbAtStartup(List<Kitty> accounts, DateTime? dt = null)
        {
            if (DesignerProperties.GetIsInDesignMode(this))
                return;
            if (accounts == null || accounts.Count == 0)
                return;
            var start = dt == null ? filtercontrol._dpFrom.SelectedDate : dt;
            var end = filtercontrol._dbTo.SelectedDate;
            List<PkeeMail> rows = new EmailsTable().GetAllEmails(start, end, EmailsTable.Inbox);

            // this adds some emails, resizes, adds some emails, resizes. ffffing nasty.

            for (int i = 0; i < rows.Count; i++)
                AddEmail2List(rows[i], true, mailbox: EmailsTable.Inbox);

            MainWindow.Instance.InitFonts();
            OptimizeSizes();
            OptimizeSizesSoon();

            Logger.Instance.Info("Done loading emails at startup");
        }

        // load emails and show user progress; doesn't really seem to work that well anymore...
        internal void LoadEmailsFromDbAtStartupSlow(List<Kitty> accounts, DateTime? dt = null)
        {
            if (accounts == null || accounts.Count == 0)
                return;
            var start = dt == null ? filtercontrol._dpFrom.SelectedDate : dt;
            var end = filtercontrol._dbTo.SelectedDate;
            List<PkeeMail> rows = new EmailsTable().GetAllEmails(start, end, EmailsTable.Inbox);

            int i = 0;
            int position = 0;
            int addthismanyatatime = 2; // 1 = doesn't resize right!

            // was 25 ms
            System.Timers.Timer timer = new System.Timers.Timer(20); // it's actually kinda cool for it not to be too fast...
            timer.Elapsed += async (sender, args) =>
            {
                timer.Stop();
                i = 0;
                // run on the main UI thread
                await Dispatcher.Invoke(async () =>
                {
                    for (; i < addthismanyatatime && position < rows.Count; i++, position++)
                    {
                        var emv = AddEmail2List(rows[position], startup: true);
                        if (!emv._pkee.folder.Equals(EmailsTable.Inbox))
                            emv.Visibility = Visibility.Collapsed;
                    }

                    MainWindow.Instance.InitFonts();
                    OptimizeSizes();
                    Debug.WriteLine("resize 1");
                });

                Dispatcher.Invoke(() =>
                {
                    MainWindow.Instance.InitFonts();
                    OptimizeSizes();
                    Debug.WriteLine("resize 2");
                });

                Debug.WriteLine("" + (position < rows.Count));
                if (position < rows.Count)
                {
                    if (timer.Enabled == false) // why the ffff was this necessary here??? something to do with multiple calls
                        timer.Start();
                    // sometimes not always added or something? 
                }
                else
                {
                    // TODO this probably doesn't need to be in a timer(?)
                    System.Timers.Timer timer = new System.Timers.Timer(5); // it's actually kinda cool for it not to be too fast...
                    timer.Elapsed += async (sender, args) =>
                    {
                        timer.Stop();
                        Dispatcher.Invoke(() =>
                        {
                            MainWindow.Instance.InitFonts();
                            OptimizeSizes();
                            Debug.WriteLine("resize 3");
                        });
                    };
                }
            };
            timer.Start();
        }

        internal int LoadNewlyDownloadedEmails(string address, int? lastrowid, string folder = EmailsTable.Inbox)
        {
            // same way to use history id? probably not?
            int add = 0;

            List<PkeeMail> rows = new EmailsTable().GetNewEmails(address, lastrowid, folder); //, f iltercontrol._ dbTo.SelectedDate);
            List<PkeeMail> ai = new List<PkeeMail>();
            foreach (PkeeMail row in rows)
            {
                if (MaybeAdd2ListControl(row)) // add a method to just add and not 'maybe'? TODO
                {
                    add++; // TODO don't bother with count, make sound instead
                    Debug.WriteLine("yes we ffffing cccc download  " + address + " " + add);
                }
                else
                    Debug.WriteLine("no ffffing download  " + address + " " + add);
            }

            return add;
        }

        internal void WindowSizeChanged()
        {
            // not the flash problem
            UIElementCollection uiec = _emailStack.Children;
            IEnumerator ie = uiec.GetEnumerator();

            while (ie.MoveNext())
            {
                if (ie.Current.GetType() != typeof(HardMail.EmailView))
                    continue;
                // EmailView ec = (EmailView)ie.Current;
            }

            if (wsiztimer.Enabled)
            {
                wsiztimer.Stop();
                wsiztimer.Start();
            }
            else
                wsiztimer.Start();
        }

        internal void OptimizeSizesSoon()
        {
            // debounced: if called again before the timer fires, the timer resets
            // so rapid calls (e.g. many emails arriving) coalesce into a single OptimizeSizes()
            _sizTimer.Stop();
            _sizTimer.Start();
        }

        internal void OptimizeSizes()
        {
            // not the flash problem
            // Logger.Instance.Info("start optimize sizes");
            // don't need to optimize subject - it uses the rest of the space
            double maxto = 10;
            double maxcc = 10;
            double maxda = 10;

            UIElementCollection uiec = _emailStack.Children;
            IEnumerator ie = uiec.GetEnumerator();

            while (ie.MoveNext())
            {
                if (ie.Current.GetType() != typeof(HardMail.EmailView))
                    continue;
                EmailView ec = (EmailView)ie.Current;
                if (ec.Visibility == Visibility.Collapsed || ec.Visibility == Visibility.Hidden)
                    continue;
                if (ec._emailTop.lbDate.ActualWidth > maxda)
                    maxda = ec._emailTop.lbDate.ActualWidth;
                if (ec._emailTop.tbToFromEmail.ActualWidth > maxto)
                    maxto = ec._emailTop._toWidth(); //  toStack.ActualWidth;
                if (ec._emailTop.ccStack.ActualWidth > maxcc)
                    maxcc = ec._emailTop._ccWidth(); //  toStack.ActualWidth;
            }

            double wfc = 1.5 / 5 * this.ActualWidth; // wtf is this?

            if (maxto == 10 && maxcc == 10 && maxda == 10)
                return; // this happens when it's too early

            if (maxto < 70)
                maxto = 70;
            if (maxto > wfc)
                maxto = wfc;

            ie = uiec.GetEnumerator();
            while (ie.MoveNext())
            {
                if (ie.Current.GetType() != typeof(HardMail.EmailView))
                    continue;
                EmailView ec = (EmailView)ie.Current;

                // make these the same so doesn't keep shifting around
                ec._emailTop.tbToFromEmail.MinWidth =
                ec._emailTop.tbToFromEmail.MaxWidth = maxto;

                var isedit = ec._emailTop.SaveButton.Visibility == Visibility.Visible;
                var cansend = ec._emailTop.SendButton.Visibility == Visibility.Visible;

                if (ec._open && !isedit && !cansend)
                    ec.ResizeBrowser();   // why do I have this? this is to resize all windows that are open during a main window resize, need
                                          // but don't do during Edit TODO
            }
        }

        /*
        // do not delete, might want to use
        private double _findHeight(EmailView target)
        {
            double height = 0;

            UIElementCollection uiec = _emailStack.Children;
            IEnumerator ie = uiec.GetEnumerator();
            while (ie.MoveNext())
            {
                // , what about settings/address box, etc height?

                //				UserControl uc = (UserControl)ie.Current;
                if (ie.Current.GetType() != typeof(HardMail.EmailTop))
                {
                }
                if (ie.Current.GetType() != typeof(HardMail.EmailView))
                    continue;
                EmailView ec = (EmailView)ie.Current;
                if (ec.Equals(target))
                    return height; //  + ec._emailTop.ActualHeight + ec._emailTop.ActualHeight;  // TODO why need 2?
                                   //return height + ec._emailTop.ActualHeight + ec._emailTop.ActualHeight;  // TODO why need 2?

                // TODO if Open need to include ec height; also this seems to be off by a little bit (padding or margin?)
                //				height += ec.ActualHeight + ec._emailTop.ActualHeight;
                height += ec._emailTop.ActualHeight
                    + ec._emailTop.Padding.Top + ec._emailTop.Padding.Bottom
                    + ec._emailTop.Margin.Top + ec._emailTop.Margin.Bottom;

                height += ec.edgeBorder.Margin.Top
                    + ec.edgeBorder.Margin.Bottom
                    + ec.edgeBorder.Padding.Top
                    + ec.edgeBorder.Padding.Bottom;

                //				height += uc.ActualHeight + uc.ActualHeight;
            }
            return height;
        }
        */

        // TODO don't bother with text for sent email; also do not call ai at startup
        internal EmailView AddEmail2List(PkeeMail mail, bool startup = false, bool hidden = false, string mailbox = EmailsTable.Inbox)
        {
            if (DesignerProperties.GetIsInDesignMode(this))
                return null;

            EmailView ec = new EmailView(this, -1);
            ec.SetEmail(mail);

            if (!mail.folder.Equals(MainWindow._mailbox))
                hidden = true;
            if (!MainWindow._address.Equals("-All-"))
                if (!Search(MainWindow._address, ec._pkee.to))
                    hidden = true;

            if (hidden)
                ec.Visibility = Visibility.Collapsed; // is hidden better???

            // respect order in the list
            for (int i = 0; i < _emailStack.Children.Count; i++)
            {
                var obj = _emailStack.Children[i];
                if (obj == null || !(obj is EmailView))
                    continue;

                var existing = obj as EmailView;
                if (existing?._pkee.date < ec._pkee.date) // insert ordered by date
                {
                    _emailStack.Children.Insert(i, ec);
                    if (!ec._pkee.ai && !ec._pkee.sent && !startup)
                    {
                        //if (ec._pkee.rowid < 0)
                        {
                            Logger.Instance.Debug("added to list, extract text for new email " + ec._pkee.subject);
                            ec.MaybeInvokeAI();
                        }
                        //else
                        //    Logger.Instance.Debug("added to list, not extracting text for email " + ec._pkee.subject);
                    }
                    ec._SetFont();
                    return ec; // inserted
                }
            }

            if (!ec._pkee.ai && !ec._pkee.sent && !startup)
            //if (ec._pkee.rowid < 0)
            {
                Logger.Instance.Debug("late extract text for new email " + ec._pkee.subject);
                ec.MaybeInvokeAI();
            }
            //else
            //   Logger.Instance.Debug("late not extract text for email " + ec._pkee.subject);

            // this is add at the end of the list or empty list or something
            _emailStack.Children.Add(ec);
            ec._SetFont();
            return ec;
        }

        internal void OpenDraft(PkeeMail draft)
        {
            if (draft == null)
                return;

            var existingWindow = ComposeWindow.FindOpenDraftWindow(draft.rowid);
            if (existingWindow != null)
            {
                if (existingWindow.WindowState == WindowState.Minimized)
                    existingWindow.WindowState = WindowState.Normal;
                existingWindow.Activate();
                return;
            }

            PkeeMail fresh = draft.rowid > 0
                ? new EmailsTable().GetEmailByRowId(draft.rowid)
                : null;
            if (fresh == null)
            {
                // Fallback if row wasn't reloaded cleanly; load html/text onto the passed object.
                fresh = draft;
                if (string.IsNullOrEmpty(fresh.html) && string.IsNullOrEmpty(fresh.text))
                    new EmailsTable().LoadHtmlAndText(fresh);
            }
            else if (!string.Equals(fresh.folder, EmailsTable.Drafts, StringComparison.OrdinalIgnoreCase))
            {
                RemoveDraftFromList(draft.rowid);
                return;
            }

            var cw = new ComposeWindow();
            cw.Show();
            cw.InitDraft(fresh);
        }

        internal void UpdateDraftInList(PkeeMail savedDraft)
        {
            if (savedDraft == null || savedDraft.rowid <= 0)
                return;

            Dispatcher.InvokeAsync(() =>
            {
                if (!string.Equals(MainWindow._mailbox, EmailsTable.Drafts, StringComparison.OrdinalIgnoreCase))
                    return;

                for (int i = 0; i < _emailStack.Children.Count; i++)
                {
                    if (_emailStack.Children[i] is EmailView ec && ec._pkee != null && ec._pkee.rowid == savedDraft.rowid)
                    {
                        ec.RefreshDraftListItem(savedDraft);
                        OptimizeSizesSoon();
                        return;
                    }
                }

                var copy = new PkeeMail
                {
                    rowid = savedDraft.rowid,
                    uid = savedDraft.uid,
                    from = savedDraft.from,
                    to = savedDraft.to,
                    cc = savedDraft.cc,
                    subject = savedDraft.subject,
                    html = savedDraft.html,
                    text = savedDraft.text,
                    folder = EmailsTable.Drafts,
                    date = savedDraft.date,
                    read = true,
                    attachments = savedDraft.attachments != null ? new List<string>(savedDraft.attachments) : new List<string>()
                };
                AddEmail2List(copy, startup: true, mailbox: EmailsTable.Drafts);
                OptimizeSizesSoon();
            });
        }

        internal void RemoveDraftFromList(int rowid)
        {
            if (rowid <= 0)
                return;

            Dispatcher.InvokeAsync(() =>
            {
                for (int i = _emailStack.Children.Count - 1; i >= 0; i--)
                {
                    if (_emailStack.Children[i] is EmailView ec &&
                        ec._pkee != null &&
                        ec._pkee.rowid == rowid &&
                        string.Equals(ec._pkee.folder, EmailsTable.Drafts, StringComparison.OrdinalIgnoreCase))
                    {
                        _emailStack.Children.RemoveAt(i);
                    }
                }
            });
        }

        internal void Compose(PkeeMail reply = null, bool forward = false, bool replyAll = false)
        {
            var cw = new ComposeWindow();
            // var x = cw.jimbo;

            // no email top???
            // x.Init(this);

            cw.Show();
            cw.InitView(reply, forward, replyAll);
            cw._emailView._emailTop.tbToFromEmail.Focus(); // TODO ffffing cccc something else grabs focus

            /*
            if (Util.InDebugMode())
                return;


            // so much work!!! ffff just use a new window!
            Logger.Instance.Debug("Compose start");
            double totalChildrenHeight = 0;

            foreach (UIElement child in _emailStack.Children)
            {
                if (child.GetType() != typeof(EmailView))
                    continue;
                totalChildrenHeight += child.DesiredSize.Height;
            }

            // window = emailstack?
            double freeVerticalSpace = this._emailStack.ActualHeight - totalChildrenHeight;

            if (freeVerticalSpace < 500)
                freeVerticalSpace = 300;
            if (freeVerticalSpace < this.ActualHeight * 0.7)
                freeVerticalSpace = this.ActualHeight * 0.7;
            if (freeVerticalSpace > 2000)
                freeVerticalSpace = 1024;

            EmailView ec = new EmailView(this, freeVerticalSpace);
            int i = 0;
            for (; i < _emailStack.Children.Count; i++)
            {
                UIElement child = _emailStack.Children[i];
                if (child.GetType() == typeof(EmailView))
                    break;
            }

            // omfg it didn't insert because the previous loop didn't find anything // TODO have this problem elsewhere???
           _emailStack.Children.Insert(i, ec);
           _emailScrollViewer.ScrollToTop(); // TODO scroll to top of compose
           // break;

            ec._emailTop.SetFrom(Reggy.GetStringValue("compose.default"));
            System.Timers.Timer timer = new System.Timers.Timer(500);
            timer.Elapsed += async (sender, args) =>
            {
                timer.Stop();
                Dispatcher.Invoke(() =>
                {
                    ec.Compose(reply, forward);
                });
            };
            timer.Start();
            */
        }

        internal async void _scrollTo(EmailView ec)
        {
            // this works with multiple open emails
            bringnextintoview(ec); // scrolldown      didn't work for lower email - maybe wait longer? or what?

            await Task.Delay(TimeSpan.FromMilliseconds(2)); // 0 does NOT work, 1 sometimes fails

            var poop = this.bringcurrentintoview(ec); // then back up again!

            if (poop)
            {
                _emailScrollViewer.ScrollToBottom();
            }
        }

        // this shows the next email at the bottom 
        private void bringnextintoview(EmailView target)
        {
            bool found = false;
            UIElementCollection uiec = _emailStack.Children;
            IEnumerator ie = uiec.GetEnumerator();
            while (ie.MoveNext())
            {
                if (ie.Current.GetType() != typeof(EmailView))
                    continue;
                EmailView ec = (EmailView)ie.Current;
                if (found)
                {
                    ec._emailTop.BringIntoView();
                    break;
                }
                if (ec.Equals(target))
                    found = true;
            }
        }

        // TODO can these two work together faster?
        private bool bringcurrentintoview(EmailView target)
        {
            int count = 0;
            int found = 0;
            UIElementCollection uiec = _emailStack.Children;
            IEnumerator ie = uiec.GetEnumerator();
            while (ie.MoveNext())
            {
                if (ie.Current.GetType() != typeof(EmailView))
                    continue;

                count++;
                EmailView ec = (EmailView)ie.Current;
                if (ec.Equals(target))
                {
                    ec._emailTop.BringIntoView();
                    found = count;
                }
            }
            return found == count;
        }

        private void InitFilter()
        {
            filtercontrol.emaillist = this;
            // buttons like day1
            filtercontrol.days1.Click += DaysClick;
            filtercontrol.fromTextbox.TextChanged += FromTextboxChanged;
            filtercontrol.toTextbox.TextChanged += FromTextboxChanged;
            filtercontrol.subjectTextbox.TextChanged += FromTextboxChanged;
            filtercontrol.bodyTextbox.TextChanged += FromTextboxChanged;
        }

        // update the list of displayed emails
        internal void Switch2Address(string email)
        {
            bool all = email.Equals("-All-");
            foreach (UIElement child in _emailStack.Children)
            {
                if (child.GetType() != typeof(EmailView))
                    continue;
                var ec = (EmailView)child;
                bool match = false;
                if (all)
                    match = true;
                else
                    match = ec._pkee.to.ToLower().Contains(email.ToLower());
                ec.Visibility = match ? Visibility.Visible : Visibility.Collapsed;  // TODO we use Hidden in other places...
            }
            OptimizeSizesSoon();
        }

        // from, to, subject, body
        protected void FromTextboxChanged(object sender, TextChangedEventArgs e)
        {
            TextBox tb = (sender) as TextBox;
            foreach (UIElement child in _emailStack.Children)
            {
                if (child.GetType() != typeof(EmailView))
                    continue;
                var ec = (EmailView)child;

                bool match =
                Search(filtercontrol.fromTextbox.Text, ec._pkee.from) &&
                Search(filtercontrol.toTextbox.Text, ec._pkee.to) &&
                Search(filtercontrol.subjectTextbox.Text, ec._pkee.subject) &&
                Search(filtercontrol.bodyTextbox.Text, ec._pkee.html);

                ec.Visibility = match ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        private bool Search(string keywords, string body)
        {
            if (keywords.Length == 0)
                return true;
            string[] words = keywords.ToLower().Split(' ');
            string lowered = body.ToLower();

            foreach (string word in words)
                if (!lowered.Contains(word))
                    return false;
            return true;
        }

        protected void DaysClick(object sender, RoutedEventArgs e)
        {
            var button = sender as Button;
            if (button.Content.ToString().Contains("24"))
            {
            }
        }

        // check if it is already in the list
        internal bool MaybeAdd2ListControl(PkeeMail mail)
        {
            if (AlreadyInList(mail))
                return false;
            AddEmail2List(mail, false);
            return true;
        }

        private bool AlreadyInList(PkeeMail mail)
        {
            UIElementCollection uiec = _emailStack.Children;
            IEnumerator ie = uiec.GetEnumerator();
            while (ie.MoveNext())
            {
                if (ie.Current.GetType() != typeof(HardMail.EmailView))
                    continue;
                EmailView ec = (EmailView)ie.Current;
                if (ec == null || ec._pkee == null)
                    continue;
                // Check by rowid (when both are set) or by uid to catch items
                // added during download that still have rowid == -1
                if (ec._pkee.rowid >= 0 && ec._pkee.rowid == mail.rowid)
                    return true;
                if (!string.IsNullOrEmpty(ec._pkee.uid) && ec._pkee.uid == mail.uid)
                    return true;
            }
            return false;
        }

        internal void RemoveViewFromList(EmailView ec)
        {
            _emailStack.Children.Remove(ec);
        }

        internal void EmailNotSent(EmailView ec)
        {
            _emailStack.Children.Remove(ec);
            OptimizeSizes();
        }

        // Helper method to find a child of a specific type within a parent element
        /*
        internal static T FindVisualChild<T>(DependencyObject parent) where T : DependencyObject           // TODO obfusgator cannot deal with this
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(parent); i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(parent, i);
                if (child is T typedChild)
                {
                    return typedChild;
                }

                T childItem = FindVisualChild<T>(child);
                if (childItem != null)
                {
                    return childItem;
                }
            }

            return null;
        }

        internal void ShowHelp()
        {
        }
        */


        internal void ShowFilter()
        {
            if (filtercontrol.Visibility == System.Windows.Visibility.Collapsed)
            {
                _emailScrollViewer.ScrollToTop();
                filtercontrol.Visibility = System.Windows.Visibility.Visible;
            }
            else
                filtercontrol.Visibility = System.Windows.Visibility.Collapsed;
        }

        internal void CloseFilter()
        {
            filtercontrol.Visibility = System.Windows.Visibility.Collapsed;
        }

        internal void DeleteEmail(EmailView emailControl, PkeeMail mail)
        {
            _emailStack.Children.Remove(emailControl);
            new EmailsTable().Delete(mail.rowid, MainWindow._mailbox);
        }

        internal void _scroll2Top(EmailView ec)
        {
            _scrollTo(ec);
        }

        /*
        internal void ShowHideSettings()
        {
            if (settingscontrol.Visibility == Visibility.Visible)
            {
                settingscontrol.Visibility = Visibility.Collapsed;
                settingscontrol.SetupControlLostFocus(null, null);
            }
            else
            {
                settingscontrol.Visibility = Visibility.Visible;
            }

            // show or hide emails if Settings is visible or not
            foreach (UIElement child in _emailStack.Children)
            {
                if (child.GetType() != typeof(EmailView))
                    continue;
                EmailView ev = (EmailView)child;
                var match = ev._pkee.folder.Equals(MainWindow._mailbox);

                if (settingscontrol.Visibility != Visibility.Visible && match)
                    child.Visibility = Visibility.Visible;
                else
                    child.Visibility = Visibility.Collapsed;
            }
        }

        internal void ShowSettings()
        {
            settingscontrol.Visibility = Visibility.Visible;
        }
        */

        internal void MakeBigger(EmailView that)
        {
            that.Height = that.ActualHeight + 400;
        }

        internal void DateRangeChanged(DateTime? oldFrom, DateTime? newFrom, DateTime? oldTo, DateTime? newTo)
        {
            Debug.WriteLine(oldFrom);
            Debug.WriteLine(newFrom);

            Debug.WriteLine(oldTo);
            Debug.WriteLine(newTo);

            long of = Util.date2Unix(oldFrom.Value);
            long nf = Util.date2Unix(newFrom.Value);
            long ot = Util.date2Unix(oldTo.Value);
            long nt = Util.date2Unix(newTo.Value);

            if (nf >= of && nt <= ot)
            {
                // user is going for a shorter time period, just filter
                foreach (UIElement child in _emailStack.Children)
                {
                    if (child.GetType() != typeof(EmailView))
                        continue;
                    var ec = (EmailView)child;
                    var timestamp = Util.date2Unix(ec._pkee.date);
                    if (timestamp < nf || timestamp > nt)
                        ec.Visibility = Visibility.Collapsed;
                }
            }
            else
            {
                // user is going for a longer time period, just reset (for now)
                for (int i = _emailStack.Children.Count - 1; i >= 0; i--)
                {
                    UIElement child = _emailStack.Children[i];
                    if (child.GetType() == typeof(EmailView))
                        _emailStack.Children.Remove(child);
                }
                var kitties = Reggy.Kitties();
                this.LoadEmailsFromDbAtStartup(kitties);
            }
        }

        internal void DeleteEmail(string email)
        {
            for (int i = _emailStack.Children.Count - 1; i >= 0; i--)
            {
                UIElement child = _emailStack.Children[i];
                if (child.GetType() != typeof(EmailView))
                    continue;
                var ec = child as EmailView;
                if (ec._pkee.received_by == email)
                    _emailStack.Children.Remove(child);
            }
        }

        internal void AddSent(PkeeMail mail)
        {
            Dispatcher.Invoke(() => // invoke on main thread
            {
                AddEmail2List(mail, true);
            });
        }

        internal void FontSice(double fontsize)
        {
            foreach (UIElement child in _emailStack.Children)
            {
                if (child.GetType() == typeof(EmailView))
                {
                    var ec = (child as EmailView);
                    ec.FontSice(fontsize);
                }
                else if (child.GetType() == typeof(AddressBookControl))
                {
                    var ab = (child as AddressBookControl);
                    ab.FontSize = fontsize;
                }
                else if (child.GetType() == typeof(FilterControl))
                {
                    var f = (child as FilterControl);
                    f.FontSize = fontsize;
                }
            }
        }
    }
}
