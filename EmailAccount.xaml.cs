using System.Windows.Controls;
using System.Windows;
using System.Windows.Controls.Primitives;
using System.Diagnostics;
using System;

#nullable disable
namespace HardMail
{
    // TODO get rid of interfaces in general
    interface AccountActionHandler
    {
        void ActionButtonClicked(EmailAccount au, Button button);
        void ChangeDefault(EmailAccount ua, bool ischecked); // TODO rename, this is changing the default send account
    }

    public partial class EmailAccount : UserControl
    {
        internal AccountActionHandler handler { get; set; } = null!;

        public Kitty kitty = new Kitty();

        internal EmailAccount()
        {
            InitializeComponent();
        }

        internal EmailAccount(Kitty kitty)
        {
            InitializeComponent();
            this.kitty = kitty;
        }

        private void DeleteAccountMouseEnter(object sender, System.Windows.Input.MouseEventArgs e)
        {
            trashimage.Source = IconImages.Get("images/_trash.color.png");
        }

        private void DeleteAccountMouseLeave(object sender, System.Windows.Input.MouseEventArgs e)
        {
            trashimage.Source = IconImages.Get("images/_trash.png");
        }

        protected void UserControlLoaded(object sender, RoutedEventArgs e)
        {
            AuthorizeButton.Click += ActionButtonClick;
            AdvancedButton.Click += AdvancedButtonClick;

            usernameTextbox.Text = kitty.name;
            addressTextbox.Text = kitty.email;

            if (!string.IsNullOrEmpty(addressTextbox.Text))
            {
                DefaultSendEmail.Visibility = Visibility.Visible;
                var addr = Reggy.GetStringValue("compose.default");
                if (!string.IsNullOrEmpty(addr))
                    if (addr.Equals(kitty.email))
                    {
                        DefaultSendEmail.IsChecked = true;
                        // DefaultSendEmail.Background = Brushes.MintCream;   doesn't work and not fully implemented
                    }
            }

            DefaultSendEmail.Click += DefaultSendEmailClick; // ffffing stupid events called too early!

            EncryptionCheckbox.IsChecked = Reggy.GetBoolValue($"{addressTextbox.Text}.encryp", true);

            EncryptionCheckbox.Checked += EncryptionChecked;
            EncryptionCheckbox.Unchecked += EncryptionUnchecked;

            var fontsize = Reggy.GetDoubleValue("fontsize");
            if (fontsize == 0 || fontsize < 8 || fontsize > 22)
            {
            }
            else
            {
                this.FontSize = fontsize;
            }

            this.addressTextbox.TextChanged += addressTextboxTextChanged;
        }

        protected void EncryptionChecked(object sender, RoutedEventArgs e)
        {
            Reggy.SetValue($"{addressTextbox.Text}.encryp", true);
        }

        protected void EncryptionUnchecked(object sender, RoutedEventArgs e)
        {
            Reggy.SetValue($"{addressTextbox.Text}.encryp", false);
        }

        internal void Init(Kitty kitty)
        {
            this.kitty = kitty;
        }

        protected void ActionButtonClick(object sender, System.Windows.RoutedEventArgs e)
        {
            if (handler != null)
                handler.ActionButtonClicked(this, sender as Button);
        }

        protected void AdvancedButtonClick(object sender, System.Windows.RoutedEventArgs e)
        {
            if (serverGrid1.Visibility == Visibility.Collapsed)
            {
                serverGrid1.Visibility = serverGrid2.Visibility = serverGrid3.Visibility = serverGrid4.Visibility = Visibility.Visible;
                AdvancedButton.Content = "Simple";
            }
            else
            {
                serverGrid1.Visibility = serverGrid2.Visibility = serverGrid3.Visibility = serverGrid4.Visibility = Visibility.Collapsed;
                AdvancedButton.Content = "Advanced";
            }
        }

        protected void addressTextboxTextChanged(object sender, TextChangedEventArgs e)
        {
            TextBox tb = sender as TextBox;
            if (tb == null)
                return;

            if (!AuthorizeButton.Content.ToString().ToLower().Equals("authorize"))
            {
                passwordGrid.Visibility = Visibility.Collapsed;
                return;
            }
            if (tb.Text.Contains("@") && tb.Text.Contains("."))
            {
                var email = tb.Text.ToLower().Trim();
                if (email.IndexOf("outlook.com") > 0 || email.IndexOf("live.com") > 0 || email.IndexOf("hotmail.com") > 0)
                {
                    passwordGrid.Visibility = Visibility.Collapsed;
                    AdvancedButton.Visibility = Visibility.Collapsed;
                    return;
                }

                if (email.IndexOf("@smtp-brevo.com") > 0)
                {
                    serverGrid1.Visibility =
                        serverGrid2.Visibility =
                        serverGrid3.Visibility =
                        serverGrid4.Visibility =
                        AdvancedButton.Visibility = Visibility.Collapsed;
                    return;
                }

                if (email.IndexOf("@gmail.com") > 0 && Reggy.GetDoubleValue($"gmail.help") < 1)
                {
                    Reggy.SetValue($"gmail.help", 1);
                    MessageBoxResult result = MessageBox.Show($"Gmail requires myezinbox use an app password. View help on setting up a Gmail app password?",
                        "You can always click Help or Google it later", MessageBoxButton.YesNo, MessageBoxImage.Question);
                    if (result == MessageBoxResult.Yes)
                    {
                        var uri = new Uri($"https://gerrysapps.com/hardmail/gmail.html");
                        MainWindow.Instance.OpenUri(uri);
                    }
                }

                if (DeleteAccountButton.Visibility != Visibility.Visible)
                {
                    passwordGrid.Visibility = Visibility.Visible;
                    passwordGrid.Visibility = Visibility.Visible;
                    AdvancedButton.Visibility = Visibility.Visible;
                }

                // Logger.De("got survice");

                var esp = MaleService.Server(tb.Text);
                if (esp != null)
                {
                    imapTextbox.Text = esp.imap;
                    imapPortTextbox.Text = esp.imap_port.ToString();
                    smtpTextbox.Text = esp.smtp;
                    smtpPortTextbox.Text = esp.smtp_port.ToString();
                    if (AdvancedButton.Content.ToString().ToLower().Equals("simple"))
                        AdvancedButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    // imapTextbox.IsReadOnly = imapPortTextbox.IsReadOnly = smtpTextbox.IsReadOnly = smtpPortTextbox.IsReadOnly = false;
                }
                else
                {
                    imapTextbox.Text =
                    imapPortTextbox.Text =
                    smtpTextbox.Text =
                    smtpPortTextbox.Text = string.Empty;
                }
            }
            else
            {
                imapTextbox.IsReadOnly =
                imapPortTextbox.IsReadOnly =
                smtpTextbox.IsReadOnly =
                smtpPortTextbox.IsReadOnly = false;
            }
        }

        protected void addressTextboxLostFocus(object sender, RoutedEventArgs e)
        {
            if (passwordGrid.Visibility != Visibility.Visible)
                return;
            if (!string.IsNullOrEmpty(imapTextbox.Text))
                return;
            if (string.IsNullOrEmpty(addressTextbox.Text))
                return;
            bool brevo = addressTextbox.Text.ToLower().IndexOf("smtp-brevo.com") >= 0;
            if (addressTextbox.Text.IndexOf(".") > addressTextbox.Text.IndexOf("@"))
                if (AdvancedButton.Content.ToString().ToLower().Equals("advanced"))
                    if (!brevo)
                        AdvancedButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
        }

        protected void usernameTextboxLostFocus(object sender, RoutedEventArgs e)
        {
            var username = usernameTextbox.Text;
            if (string.IsNullOrEmpty(username))
                return;
            kitty.name = username;
            Reggy.SetValue($"{kitty.email}.name", kitty.name);
        }

        protected void DefaultSendEmailClick(object sender, RoutedEventArgs e)
        {
            handler.ChangeDefault(this, (sender as RadioButton).IsChecked.Value);
            Reggy.SetValue("compose.default", this.addressTextbox.Text);
        }

        protected void DefaultSendEmailIsEnabledChanged_not_used(object sender, DependencyPropertyChangedEventArgs e)
        {
            Debug.WriteLine(sender.ToString());
        }

        internal void SetFontSize(double fontsize, bool larger)
        {
            this.FontSize =
            AdvancedButton.FontSize =
                AuthorizeButton.FontSize =
                DefaultSendEmail.FontSize =
                addressTextblock.FontSize =
                addressTextbox.FontSize =
                imapPortTextbox.FontSize =
                imapTextblock.FontSize =
                imapTextbox.FontSize =
                imapportTextblock.FontSize =
                //passwordGrid.FontSize =
                //passwordGrid.FontSize =
                passwordTextblock.FontSize =
                passwordTextbox.FontSize =
                passwordTextbox.FontSize =
                passwordTextbox.FontSize =
                //serverGrid1.FontSize =
                //serverGrid2.FontSize =
                //serverGrid3.FontSize =
                //serverGrid4.FontSize =
                smtpPortTextbox.FontSize =
                smtpTextblock.FontSize =
                smtpTextbox.FontSize =
                smtpportTextblock.FontSize =
                usernameTextblock.FontSize =
                usernameTextbox.FontSize =
                usernameTextbox.FontSize =
                    fontsize;
        }

        protected void passwordChanged(object sender, RoutedEventArgs e)
        {
            passwordTextblock.Visibility = string.IsNullOrEmpty(passwordTextbox.Password) ? Visibility.Visible : Visibility.Collapsed;
        }
    }
}
