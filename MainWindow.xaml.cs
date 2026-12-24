using Microsoft.Web.WebView2.Wpf;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

#nullable disable
// https://www.makeuseof.com/tag/9-cleanest-safest-websites-download-free-software-windows/

// dotnet publish -p:PublishProfile=x64 
namespace HardMail
{
    // https://console.cloud.google.com/
    public partial class MainWindow : Window
    {
        public static string _copyright = "Copyright (c) 2023 - 2026 GerrysApps.com All rights reserved";

        internal static MainWindow Instance;
        internal static string _currentversion = "20261222";

        internal TopBarWindow _topbarWindow = new TopBarWindow();

        internal static string _mailbox = "Inbox"; // TODO can we remove this?
        internal static string _address = "-All-"; // TODO can we remove this?

        private List<ReaderThread> _readerThreads = new List<ReaderThread>();

        private bool _mainWindowMaximixed = false;

        private DispatcherTimer _afterWindowLoadTimer = new DispatcherTimer(); // called once at beginning
        private DispatcherTimer _placeTopbarWindow = new DispatcherTimer(); // called on every MainWindowStateChanged

        private bool _mainWindowMinimized = false;

        private int _totalread = 0;
        private int _attachCount = 0;

        // location/size
        private double _wleft = 0;
        private double _wtop = 0;
        private double _wheight = 0;
        private double _wwidth = 0;
        private Window _helpWindow = null;
        private bool _allowExit = false;
        private bool _exitInProgress = false;

        public MainWindow()
        {
            Logger.Instance.Info("myezinbox starting...");
            Instance = this;

            this._topbarWindow.mainToolbar.SetVersion(_currentversion);

            // check for previous chatgpt key
            var oldkey = Reggy.GetStringValue("apikey");
            if (!string.IsNullOrEmpty(oldkey))
            {
                var newkey = Reggy.GetStringValue("apikey.1");
                if (string.IsNullOrEmpty(newkey))
                    Reggy.SetValue("apikey.1", oldkey); // save in new place
                Reggy.Delete("apikey");
            }

            int x, y, w, h;
            Reggy.GetSizeLocation(out w, out h, out x, out y);
            if (w > 0 && w < 5000)
                this.Width = w;
            if (h > 0 && h < 5000)
                this.Height = h;
            if (x > 0 && x < 5000)
                this.Left = x;
            if (y > 0 && y < 5000)
                this.Top = y;

            this.SizeChanged += WindowSizeChanged;
        }

        protected void WindowLoaded(object sender, RoutedEventArgs e)
        {
            InitializeComponent();

            Mouse.OverrideCursor = Cursors.Wait;
            _topbarWindow.mwa = this;

            Logger.Instance.Info("WindowLoaded");

            var color = SetupControl.LoadSelectedColor();
            if (color != null)
                emailListControl.Background = (Brush)new BrushConverter().ConvertFromString(color);

            SizeAndPlaceTopbar();
            _topbarWindow.Show();

            MaleService.Initialize();

            HATHelper.CleanUpAtLaunch(); // clean up old files

            _placeTopbarWindow.Tick += new EventHandler(PlaceTopBarWindow);

            _topbarWindow.mainToolbar.DownloadButton.Click += DownloadButtonClick;
            _topbarWindow.mainToolbar.ComposeButton.Click += ComposeButtonClick;
            _topbarWindow.mainToolbar.SettingsButton.Click += SettingsButtonClick;
            _topbarWindow.mainToolbar.AddressButton.Click += AddressButtonClick;
            _topbarWindow.mainToolbar.FilterButton.Click += FilterButtonClick;
            _topbarWindow.mainToolbar.HelpButton.Click += HelpButtonClick;

            // needed this to size things after the window is *really* loaded
            _afterWindowLoadTimer.Tick += new EventHandler(AfterWindowLoadEvent); // TODO make this not registered more than once
            _afterWindowLoadTimer.Interval = new TimeSpan(0, 0, 0, 0, 5);
            _afterWindowLoadTimer.Start();

            _topbarWindow.Owner = this;

            // if (!Util.InDebugMode())
            {
                // Logger.Instance.Debug("Debug mode - not checking for email automatically");
                var minutes = Reggy.GetDoubleValue("email.check.minutes");
                if (minutes > 5)
                {
                    GetMailInBackground();
                    Poller.Start();
                }
            }

            MaybeCheckVersion(); // TODO don't do this now
            Mouse.OverrideCursor = Cursors.Arrow;

            string[] words = { "   Ready when u are...   ", "   Hi   ", "   Good day!   ", 
                               "   Howdy!   ", "   Cool   ", "   Nice!   ", "   Your inbox awaits   ", 
                               "   Ready!   ", 
                               "   🐶   ", "   🐱   ", "   😊   " };
            int index = new Random().Next(words.Length);
            TitleMessage(words[index], tooltip: false, timestamp: false);

            // cool way to fade, but up
            /*
            DoubleAnimation animation = new DoubleAnimation
            {
                From = 0,
                To = 1,
                Duration = new Duration(TimeSpan.FromMilliseconds(300))
            };
            this.BeginAnimation(OpacityProperty, animation);
            */

            if (!Util.InDebugMode())
                GetMailInBackground();
        }

        internal void HideYourself()
        {
            // if (this.WindowState == WindowState.Minimized)
            //this.Hide();
        }

        // WindowState previousstate = WindowState.Normal;
        protected void MainWindowStateChanged(object sender, EventArgs e)
        {
            if (this.WindowState == WindowState.Minimized)
                _topbarWindow.Visibility = Visibility.Hidden;

            if (this.WindowState == WindowState.Maximized)
            {
                _topbarWindow.Visibility = Visibility.Hidden;

                // too early, do this in a bit
                _placeTopbarWindow.Interval = new TimeSpan(0, 0, 0, 0, 99);
                _placeTopbarWindow.Start();

                _topbarWindow.Left = 9;
                _topbarWindow.Top = 0 + 4;
            }

            if (this.WindowState == WindowState.Normal)
            {
            }

            _mainWindowMaximixed = this.WindowState == WindowState.Maximized;
            _mainWindowMinimized = this.WindowState == WindowState.Minimized;
        }

        // make sure the top bar is visible, except this doesn't work
        private void PlaceTopBarWindow(object? sender, EventArgs e)
        {
            _placeTopbarWindow.Stop();
            _topbarWindow.Left = 9;
            _topbarWindow.Top = 0;
            _topbarWindow.Visibility = Visibility.Visible;
        }

        internal void DeleteEmail(string email)
        {
            emailListControl.DeleteEmail(email);
        }

        internal void TellUser(string title, string message)
        {
            MessageBox.Show(message, title);
        }

        // this is the selected email in the main toolbar changed
        internal void EmailChanged(EmailAddrezz? selectedBox)
        {
            var box = _topbarWindow.mainToolbar.EmailSelector;
            string selected = "-All-";
            if (selectedBox != null)
                selected = selectedBox.Email;
            else if (box.SelectedIndex < box.Items.Count)
                selected = (box.Items[box.SelectedIndex] as EmailAddrezz).Email;
            _address = selected;
            emailListControl.Switch2Address(selected);
        }

        internal void MailboxChanged(Mailbox? selectedBox)
        {
            var box = _topbarWindow.mainToolbar.MailBoxSelector;

            string selected = "Inbox"; // TODO don't use string all over
            if (selectedBox != null)
                selected = selectedBox.Name;
            else if (box.SelectedIndex < box.Items.Count)
                selected = (box.Items[box.SelectedIndex] as Mailbox).Name;
            _mailbox = selected;

            if (selected.Equals("Inbox"))
            {
                this._topbarWindow.mainToolbar.DownloadButton.Visibility =
                this._topbarWindow.mainToolbar.ComposeButton.Visibility =
                this._topbarWindow.mainToolbar.FilterButton.Visibility =
                    Visibility.Visible;
                EmailListControl._inbox = true;
            }
            else // Send, Drafts, Spam
            {
                this._topbarWindow.mainToolbar.DownloadButton.Visibility =
                this._topbarWindow.mainToolbar.ComposeButton.Visibility =
                this._topbarWindow.mainToolbar.FilterButton.Visibility =
                    Visibility.Collapsed;
                EmailListControl._inbox = false;
            }

            emailListControl.Switch2Box(selected);
        }

        private void SizeAndPlaceTopbar()
        {
            int offset = 12; // 9;
            _topbarWindow.Left = this.Left + offset; // was good
            _topbarWindow.Top = this.Top + 2;

            // very strange... if I don't set the width Windows makes it very wide
            if (ActualWidth > 100)
                _topbarWindow.Width = this.ActualWidth - (158 + offset); // 147 is good, except when max then a bit more is better
            _topbarWindow.MaxHeight = 27;
        }

        internal void TitleMessageThreadSafe(string msg, bool replace = false, bool tooltip = true, bool timestamp = false)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                TitleMessage(msg, replace, tooltip, timestamp);
            });
        }

        internal void Warn(string msg, string title = "Warning")
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                MessageBox.Show(msg, title);
            });
        }

        internal void TitleMessage(string msg, bool replace = false, bool tooltip = true, bool timestamp = false)
        {
            var ts = Util.HHMMSSTimeStamp();
            msg = msg.Trim();
            msg = timestamp ? $"   {ts} {msg}   " : $"   {msg}   ";
            _topbarWindow.mainToolbar.StatusLabel.Content = msg;
            if (tooltip)
                Stack(msg, replace);
        }

        private void Stack(string msg, bool replace)
        {
            var current = _topbarWindow.mainToolbar.MainLabel.ToolTip.ToString();
            if (replace)
            {
                var lines = current.Split('\n');
                if (lines.Length > 0)
                    _topbarWindow.mainToolbar.MainLabel.ToolTip = $"{msg}\n{lines[lines.Length - 1]}";
                else
                    _topbarWindow.mainToolbar.MainLabel.ToolTip = msg; // should not happen
            }
            else
                _topbarWindow.mainToolbar.MainLabel.ToolTip = $"{msg}\n{current}";
        }

        internal void OpenLog()
        {
            var path = Logger.Path();
            var uri = new Uri($"file://{path}");
            OpenUri(uri);
        }

        internal Window OpenUri(Uri uri)
        {
            Window newWindow = new Window();
            newWindow.Width = 800;
            newWindow.Height = 900;

            WebView2 newWebView = new WebView2();
            newWebView.Source = uri;
            newWindow.Content = newWebView;
            newWindow.Show();
            return newWindow;
        }

        public void FilterButtonClick(object sender, RoutedEventArgs e)
        {
            emailListControl.ShowFilter();
        }

        protected void AddressButtonClick(object sender, RoutedEventArgs e)
        {
            if (AddressesWindow.Instance != null)
                AddressesWindow.Instance.Close();
            else
                new AddressesWindow().Show();
        }

        protected void SettingsButtonClick(object sender, RoutedEventArgs e)
        {
            if (SettingsWindow.Instance != null)
                SettingsWindow.Instance.Close();
            else
                new SettingsWindow().Show();
        }

        // WindowLoaded is too soon to optimize, must be a slight delay
        protected void AfterWindowLoadEvent(object? sender, EventArgs e)
        {
            _afterWindowLoadTimer.Stop();

            var originalIcon = this.Icon;
            this.Icon = null;
            this.Icon = originalIcon;
        }

        protected void HelpButtonClick(object sender, RoutedEventArgs e)
        {
            if (_helpWindow != null)
            {
                _helpWindow.Close();
            }
            else
            {
                Uri uri = new Uri($"https://GerrysApps.com/myezinbox/help.html");
                _helpWindow = OpenUri(uri);
                _helpWindow.Closed += (s, args) => _helpWindow = null;
            }
        }

        protected void ComposeButtonClick(object sender, RoutedEventArgs e)
        {
            emailListControl.Compose();
        }

        protected void DownloadButtonClick(object sender, RoutedEventArgs e)
        {
            if (ReaderThread.threadcount < 1)
                GetMailInBackground();
        }

        internal void GetMailInBackground()
        {
            lock (this)
            {
                this._totalread = 0;
                this._attachCount = 0;

                _readerThreads = new List<ReaderThread>();

                List<Kitty> addresses = Reggy.Kitties();
                if (addresses.Count == 0)
                    return;

                _topbarWindow.mainToolbar.DownloadButton.IsEnabled = false;
                TitleMessageThreadSafe("   Download'in...    ", replace: false, tooltip: true, timestamp: false);

                EmailsTable emailsTable = new EmailsTable();
                ReaderThread.threadcount = addresses.Count;

                // TODO somehow the total doesn't get reset to 0?
                foreach (var kitty in addresses)
                {
                    bool brevo = kitty.email.ToLower().IndexOf("smtp-brevo.com") >= 0;
                    if (brevo)
                    {
                        ReaderThread.threadcount--;
                        continue;
                    }

                    var rt = new ReaderThread();
                    _readerThreads.Add(rt);

                    rt.ReaderFinishedEvent += this.ReaderFinishedEventHandler!;

                    int? lastrowid = MaxRowId(kitty.email, "Inbox");
                    rt.run(kitty.email, kitty.password, lastrowid, spam: false);
                }
                _topbarWindow.mainToolbar.DownloadButton.IsEnabled = true;
            }
        }

        // called by each reader thread when done
        internal void ReaderFinishedEventHandler(object sender, EventArgs e)
        {
            ReaderThread rt = (ReaderThread)sender;
            Debug.WriteLine("done reading " + rt.email);

            // main thread
            Application.Current.Dispatcher.Invoke(() =>
            {
                var downloaded = EmailListControl.Instance.LoadNewlyDownloadedEmails(rt.email, rt.lastrowid); // this eventually hits a GUI call ;-(
                if (downloaded > 0)
                {
                    InitFonts();
                    OptimizeSizesAfterDelay();
                }

                if (ReaderThread.threadcount > 0)
                    return;

                // rest of this is just notifying the user how many emails read
                if (_totalread == 0)
                {
                    Random rand = new Random();
                    string[] words = { "   Nada...   ", "   Zilch...   ", "   No email 4u!   ", "   Noth'in...   ", "   Zippo...   ", "   Too soon...   ", "   Foobar!   ", "   😕   " };
                    int index = rand.Next(words.Length);
                    TitleMessage(words[index]);
                }
                // TODO this is different for outlook
                else if (_attachCount > 0)
                    TitleMessage("   Retrieved " + _totalread + " email(s) with " + _attachCount + " attachment(s) saved to Downloads   ");
                else
                    TitleMessage("   Retrieved " + _totalread + " email(s)   ");
            });
        }

        private void OptimizeSizesAfterDelay()
        {
            emailListControl.OptimizeSizesSoon();
            Task.Run(async () => await ClientIdProvider.GetClientIdAsync());
        }

        private void MaybeCheckVersion()
        {
            var seconds = Reggy.GetDoubleValue("versioncheck");
            var now = Util.date2Unix(DateTime.Now);
            if (seconds == 0)
            {
                Reggy.SetValue("versioncheck", now);
                return;
            }
            var diff = now - seconds;

            var days = 7;
            var minimum = days * 24 * 60 * 60;
            if (diff < minimum)
                return;
            Reggy.SetValue("versioncheck", now);
            Logger.Instance.Info("Check version...");
            System.Timers.Timer timer = new System.Timers.Timer(90 * 1000);
            timer.Elapsed += async (sender, args) =>
            {
                timer.Stop();
                try
                {
                    var version = await Httper.GetAsync("http://GerrysApps.com/hardmail/version.txt");

                    // old format 1.0.1234
                    // new format 20250101

                    var compare = _currentversion.CompareTo(version.ToString().Trim()); // less than, means upgrade
                    if (compare < 0)
                        TitleMessageThreadSafe($"   Visit GerrysApps.com to download new version {version}   ", tooltip: false, timestamp: false);
                }
                catch (Exception ex)
                {
                    Logger.Instance.Error("failed to get last version " + ex);
                }
            };

            timer.Start();
        }

        internal void StartReading(string email)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                Mouse.OverrideCursor = Cursors.Wait;
            });
        }

        internal void WindowSizeChanged(object sender, SizeChangedEventArgs e_not_used)
        {
            // TODO consider a timer? probably called a lot - actually not really?
            emailListControl.WindowSizeChanged();

            // TODO ignore changes of less than 1% or so
            if (this == null || this.Left == 0)
                return;
            _wleft = this.Left;
            _wtop = this.Top;
            _wheight = this.ActualHeight;
            _wwidth = this.ActualWidth;
            SizeAndPlaceTopbar();
        }

        internal bool SendMail(string text)
        {
            if (string.IsNullOrEmpty(text))
                return false;
            var email = Reggy.GetStringValue("compose.default");
            if (email == null)
            {
                var kitties = Reggy.Kitties();
                if (kitties.Count > 0)
                    email = kitties[0].email;
            }

            if (email == null)
            {
                MessageBox.Show("You haven't added your email address - unable to send feedback. Or manually send to " + Langwage.MyEmail, "Oops");
                return false;
            }

            var password = PassMan.Get(email);
            if (password == null)
                return false;

            Application.Current.Dispatcher.Invoke(() =>
            {
                MaleService.SendFeedback("myezinbox Feedback", text, email, password);
                TitleMessage("Feedback is on it's way...", tooltip: false, timestamp: false);
            });

            return true;
        }

        internal bool SendMail(PkeeMail mail)
        {
            var sent = MaleService.SendEmail(mail); // TODO blocks(!?)
            if (sent == false)
                return false;

            // TODO compose window again if it failed

            mail.sent = true;
            emailListControl.AddSent(mail);
            TitleMessageThreadSafe("Email sent", tooltip: false, timestamp: false);
            return true;
        }

        // MainGui.Auth
        public void Reauth(string address)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                TitleMessage(address);
                MessageBox.Show("Please authorize: " + address, "Google requires reauthorization for email " + address + ", because Google");
            });
        }

        // TODO this does not belong here
        public void YouGotMail(PkeeMail email)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                var inserted = EmailProcessor.YouGotMail(email);
                if (inserted)
                {
                    _totalread++;
                    _attachCount += email.attachments.Count;
                }
            });
        }

        // "Q" is the strange parameter name used by google's api for a date

        internal int? MaxRowId(string address, string folder)
        {
            List<PkeeMail> last = new EmailsTable().GetLastReceivedBy(address, folder);
            if (last.Count == 1)
                return last[0].rowid;
            return null;
        }

        protected void WindowLocationChanged(object sender, EventArgs e)
        {
            if (this == null || this.Left == 0)
                return;
            _wleft = this.Left;
            _wtop = this.Top;
            _wheight = this.ActualHeight;
            _wwidth = this.ActualWidth;
            SizeAndPlaceTopbar();
        }

        private void SaveWindowPlacementAndExit()
        {
            if (_wwidth > -1 && _wheight > 1)
                if (!_mainWindowMaximixed)
                    Reggy.SaveSizeLocation((int)_wwidth, (int)_wheight, (int)_wleft, (int)_wtop);
            Environment.Exit(0); // why did this get stuck?
        }

        protected void MainWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            if (_allowExit)
            {
                SaveWindowPlacementAndExit();
                return;
            }

            var openComposeWindows = ComposeWindow.GetOpenWindows();
            if (openComposeWindows.Count == 0)
            {
                SaveWindowPlacementAndExit();
                return;
            }

            e.Cancel = true;
            if (_exitInProgress)
                return;

            _exitInProgress = true;
            HandleExitWithOpenComposeWindowsAsync();
        }

        private async void HandleExitWithOpenComposeWindowsAsync()
        {
            try
            {
                var openComposeWindows = ComposeWindow.GetOpenWindows();
                int activeDraftCount = 0;
                int sendingCount = 0;

                foreach (var cw in openComposeWindows)
                {
                    var (hasDraft, isSending) = await cw.FlushDraftForAppExitAsync();
                    if (isSending)
                        sendingCount++;
                    else if (hasDraft)
                        activeDraftCount++;
                }

                if (sendingCount > 0 || activeDraftCount > 0)
                {
                    string message;
                    if (sendingCount > 0 && activeDraftCount > 0)
                        message = "An email is currently being sent and you have an open draft (saved to Drafts).\n\nExit myezinbox anyway?";
                    else if (sendingCount > 0)
                        message = "An email is currently being sent.\n\nExit myezinbox anyway?";
                    else if (activeDraftCount == 1)
                        message = "You have an open compose window. Your draft has been saved to Drafts.\n\nExit myezinbox anyway?";
                    else
                        message = $"You have {activeDraftCount} open compose windows. Your drafts have been saved to Drafts.\n\nExit myezinbox anyway?";

                    if (WindowState == WindowState.Minimized)
                        WindowState = WindowState.Normal;
                    Activate();

                    var choice = MessageBox.Show(
                        this,
                        message,
                        "Open Draft",
                        MessageBoxButton.YesNo,
                        MessageBoxImage.Question,
                        MessageBoxResult.No);

                    if (choice != MessageBoxResult.Yes)
                        return;
                }

                foreach (var cw in ComposeWindow.GetOpenWindows())
                    cw.CloseWithoutSavingDraft();

                _allowExit = true;
                SaveWindowPlacementAndExit();
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("HandleExitWithOpenComposeWindowsAsync failed: " + ex);
            }
            finally
            {
                _exitInProgress = false;
            }
        }

        internal void SetCursor(bool wait)
        {
            if (wait)
                Mouse.OverrideCursor = Cursors.Wait;
            else
                Mouse.OverrideCursor = Cursors.Arrow;
        }

        internal void FoodbarMouseMove(object sender, MouseEventArgs e)
        {
            // childwindow?  http://www.c-sharpcorner.com/uploadfile/mahesh/wpf-child-window/
            if (e.LeftButton == MouseButtonState.Pressed) //  && 
            {
                try
                {
                    if (this.Dispatcher.CheckAccess())
                        this.DragMove();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("what the heck drag move????? " + ex);
                    Console.WriteLine("DragMove() " + ex);
                }
            }
            base.OnMouseMove(e);
        }

        internal void FontSice(double fontsize)
        {
            emailListControl.FontSice(fontsize);
        }

        internal void InitFonts()
        {
            var fontsize = Reggy.GetDoubleValue("fontsize");
            if (fontsize == 0 || fontsize < 8 || fontsize > 22)
                return;
            emailListControl.FontSice(fontsize);
        }

        internal async void MainWindowKeyDown(object sender, KeyEventArgs e)
        {
            Key key = (e.Key == Key.System ? e.SystemKey : e.Key);
            if (Keyboard.Modifiers == ModifierKeys.Alt)
            {
                if (key == Key.Y)
                {
                    Debug.WriteLine("you picked up alt-y");         // this works
                }
            }

            if (e.Key == Key.Z && Keyboard.Modifiers == ModifierKeys.Control)
            {
                e.Handled = true;
            }
            if (e.Key == Key.A && Keyboard.Modifiers == ModifierKeys.Control)
            {
                _topbarWindow.mainToolbar.AddressButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                e.Handled = true; // Prevent further processing if needed
            }
            if (e.Key == Key.D && Keyboard.Modifiers == ModifierKeys.Control)
            {
                _topbarWindow.mainToolbar.DownloadButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); // button click
                e.Handled = true; // Prevent further processing if needed
            }
            if (e.Key == Key.L && Keyboard.Modifiers == ModifierKeys.Control)
            {
                this.OpenLog();
            }
            if (e.Key == Key.N && Keyboard.Modifiers == ModifierKeys.Control)
            {
                _topbarWindow.mainToolbar.ComposeButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); // button click
            }
            if (e.Key == Key.S && Keyboard.Modifiers == ModifierKeys.Control)
            {
                Debug.WriteLine($"send or settings");
                _topbarWindow.mainToolbar.SettingsButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); // mouse click click mouse simulate mouse click
                e.Handled = true; // Prevent further processing if needed
            }
            if (e.Key == Key.H && Keyboard.Modifiers == ModifierKeys.Control)
            {
                _topbarWindow.mainToolbar.HelpButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                e.Handled = true; // Prevent further processing if needed
            }
            if (e.Key == Key.F && Keyboard.Modifiers == ModifierKeys.Control)
            {
                _topbarWindow.mainToolbar.FilterButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                e.Handled = true; // Prevent further processing if needed
            }
        }

        internal bool AuthorizeOutlook(string email)
        {
            Dispatcher.Invoke(() => // invoke on main thread
            {

            });
            return false;
        }
    }
}
