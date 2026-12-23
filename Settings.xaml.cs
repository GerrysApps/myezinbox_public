using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

#nullable disable
namespace HardMail
{
    public partial class SetupControl : UserControl, AccountActionHandler
    {
        internal EmailListControl? emailListControl { get; set; } = null;

        internal static SetupControl Instance;

        private AiService _chat = null; // used for test conversation

        public SetupControl()
        {
            Instance = this;
            InitializeComponent();

            if (Util.InDebugMode())
            {
                //this.Background = Brushes.AntiqueWhite;
            }
        }

        protected void SetupControlLoaded(object sender, RoutedEventArgs e)
        {
            LoadSelectedColor();

            UIElementCollection uiec = emailAddressStack.Children;
            EmailAccount ua;
            List<Kitty> kitties = Reggy.Kitties();
            foreach (Kitty kitt in kitties)
            {
                // add a EmailAccount for each
                ua = new EmailAccount(kitt);
                ua.handler = this;

                ua.Init(kitt); // this blows up when in constructor because GUI is NOT ready

                //TODO                ua.p asswordTextbox.Password = kitt.password;
                uiec.Add(ua);
                {
                    // ua.AuthorizeButton.Content = RemoveAccount;
                    ua.AuthorizeButton.Visibility = Visibility.Collapsed;
                    ua.EncryptionCheckbox.Visibility =
                    ua.EncryptionLabel.Visibility =
                    ua.DeleteAccountButton.Visibility = Visibility.Visible;
                    ua.DeleteAccountButton.Click += DeleteAccount;
                    ua.DeleteAccountButton.Tag = ua;
                    ua.addressTextbox.IsReadOnly = true;
                    ua.DefaultSendEmail.Visibility = Visibility.Visible;
                    ua.AdvancedButton.Visibility =
                    ua.passwordGrid.Visibility = ua.serverGrid1.Visibility = ua.serverGrid2.Visibility = ua.serverGrid3.Visibility = ua.serverGrid4.Visibility = Visibility.Collapsed;

                    // hide for now
                    // ua.EncryptionCheckbox.Visibility = ua.EncryptionLabel.Visibility = Visibility.Collapsed;
                }
            }

            ua = new EmailAccount();
            ua.handler = this;
            ua.serverGrid1.Visibility = ua.serverGrid2.Visibility = ua.serverGrid3.Visibility = ua.serverGrid4.Visibility = Visibility.Collapsed;
            ua.passwordGrid.Visibility =
            ua.AdvancedButton.Visibility = Visibility.Visible;

            ua.DefaultSendEmail.Visibility = Visibility.Hidden; // use the space

            ua.DeleteAccountButton.Visibility =
            ua.EncryptionCheckbox.Visibility =
            ua.EncryptionLabel.Visibility = Visibility.Collapsed;

            uiec.Add(ua);

            AIFromFilterTextbox.Text = Util.GetString(Reggy.GetStringValue("aifromfilter"));
            AIToFilterTextbox.Text = Util.GetString(Reggy.GetStringValue("aitofilter"));

            Agree1.IsChecked = Reggy.GetBoolValue("agree1");
            Agree2.IsChecked = Reggy.GetBoolValue("agree2");
            Agree3.IsChecked = Reggy.GetBoolValue("agree3");

            gptApi.IsEnabled = true; // ChatGPTAccepted();

            if (Reggy.GetDoubleValue("newbiemsg") != 23)
                NewbieMessage.Visibility = Visibility.Visible;

            int xyz = (int)Reggy.GetDoubleValue("email.check.minutes");
            MinutesTextbox.Text = xyz.ToString();

            MinutesTextbox.TextChanged += MinutesTextboxTextChanged;

            InitAISettings();
            InitFonts();
            InitLabels();
        }

        private void InitAISettings()
        {
            int selected = AiService.OpenRouterProviderIndex;
            _apiPicker.SelectedIndex = selected;
            AISelectionChanged(selected);

            string tmp = "HardMailAI";
            var codec = new Codec($"{tmp}.apikey");
            var encrypted = Reggy.GetStringValue($"apikey.{selected}");
            _apiKey.Password = string.IsNullOrEmpty(encrypted) ? string.Empty : (codec.Decrypt(encrypted) ?? string.Empty);

            InitModelPicker();
        }

        private void InitModelPicker()
        {
            _modelPicker.SelectionChanged -= _modelPickerSelectionChanged;
            _customModelTextbox.TextChanged -= _customModelTextboxTextChanged;

            _modelPicker.ItemsSource = AiService.OpenRouterModels;

            string savedModel = Reggy.GetStringValue("openrouter.model");
            string savedCustom = Reggy.GetStringValue("openrouter.custom_model") ?? string.Empty;

            if (string.IsNullOrWhiteSpace(savedModel))
            {
                savedModel = AiService.DefaultOpenRouterModel;
            }

            int matchIndex = AiService.OpenRouterModels.FindIndex(m =>
                string.Equals(m.Id, savedModel.Trim(), StringComparison.OrdinalIgnoreCase));

            if (matchIndex >= 0)
            {
                _modelPicker.SelectedIndex = matchIndex;
                _customModelTextbox.Text = savedCustom;
            }
            else
            {
                int customIndex = AiService.OpenRouterModels.FindIndex(m => m.Id == AiService.CustomModelId);
                _modelPicker.SelectedIndex = customIndex >= 0 ? customIndex : 0;
                _customModelTextbox.Text = savedModel.Trim();
            }

            UpdateCustomModelVisibility();
            UpdateModelNotice();

            _modelPicker.SelectionChanged += _modelPickerSelectionChanged;
            _customModelTextbox.TextChanged += _customModelTextboxTextChanged;
        }

        private void _modelPickerSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_modelPicker.SelectedItem is AiService.OpenRouterModelOption option)
            {
                Reggy.SetValue("openrouter.model", option.Id);
                UpdateCustomModelVisibility();
                UpdateModelNotice();
            }
        }

        private void _customModelTextboxTextChanged(object sender, TextChangedEventArgs e)
        {
            Reggy.SetValue("openrouter.custom_model", _customModelTextbox.Text.Trim());
            UpdateModelNotice();
        }

        private void UpdateCustomModelVisibility()
        {
            bool isCustom = _modelPicker.SelectedItem is AiService.OpenRouterModelOption option &&
                            string.Equals(option.Id, AiService.CustomModelId, StringComparison.OrdinalIgnoreCase);
            var visibility = isCustom ? Visibility.Visible : Visibility.Collapsed;
            _customModelLabel.Visibility = visibility;
            _customModelContainer.Visibility = visibility;
        }

        private void UpdateModelNotice()
        {
            if (_modelPicker.SelectedItem is not AiService.OpenRouterModelOption option)
                return;

            AISelectionNotice.Visibility = Visibility.Visible;
            if (string.Equals(option.Id, "openrouter/auto", StringComparison.OrdinalIgnoreCase))
            {
                AISelectionNotice.Content = "OpenRouter automatically routes to a reliable paid model for each request.";
            }
            else if (string.Equals(option.Id, "openrouter/free", StringComparison.OrdinalIgnoreCase))
            {
                AISelectionNotice.Content = "Uses OpenRouter's free router (no cost, but often rate-limited or slower).";
            }
            else if (string.Equals(option.Id, AiService.CustomModelId, StringComparison.OrdinalIgnoreCase))
            {
                string custom = _customModelTextbox.Text.Trim();
                AISelectionNotice.Content = string.IsNullOrEmpty(custom)
                    ? "Enter any OpenRouter model ID (see Browse OpenRouter models above)."
                    : $"Using custom OpenRouter model: {custom}";
            }
            else
            {
                AISelectionNotice.Content = $"Using OpenRouter model: {option.Id}";
            }
        }

        private void InitAISettings_old()
        {
            string localUrl = Reggy.GetStringValue("janaiserverurl");
            _uri.Text = string.IsNullOrEmpty(localUrl) ? "http://127.0.0.1:1337/v1" : localUrl;

            // set the value *then* we can register the handler
            var selected = (int)Reggy.GetDoubleValue($"apiprovider");
            if (selected != 0)
            {
                _apiPicker.SelectedIndex = (int)selected;
            }
            _apiPicker.SelectionChanged += _apiPickerSelectionChanged;
            AISelectionChanged(selected);

            string tmp = "HardMailAI";
            var codec = new Codec($"{tmp}.apikey");

            // openrouter trick
            if (selected == 4)
                selected = 3;

            var encrypted = Reggy.GetStringValue($"apikey.{selected}");
            _apiKey.Password = codec.Decrypt(encrypted);
        }

        protected void DeleteAccount(object sender, RoutedEventArgs e)
        {
            var butt = sender as Button;
            var ea = butt.Tag as EmailAccount;
            var email = EmailUtil.Strip(ea.addressTextbox.Text);

            MessageBoxResult result = MessageBox.Show($"Completely remove {email} from myezinbox?",
                                      "Please confirm",
                                      MessageBoxButton.YesNo,
                                      MessageBoxImage.Question);
            if (result != MessageBoxResult.Yes)
                return;

            Reggy.RemoveEmail(email);
            new EmailsTable().DeleteAll(email);
            // TODO need to remove from the current display too

            TokenCacheHelper.Delete(email);

            // keep this for when we have multiple emails but keep an empty one
            emailAddressStack.Children.Remove(ea);

            MainWindow.Instance.DeleteEmail(email);

            OutlookService.RemoveTokens(email);
        }

        protected void MinutesTextboxTextChanged(object sender, TextChangedEventArgs e)
        {
            var min = 3;
            if (int.TryParse(MinutesTextbox.Text, out int minutes))
            {
                if (minutes == 0)
                {
                    // okay
                }
                else if (minutes < min)
                {
                    // MinutesTextbox.Text = min.ToString();
                    MainWindow.Instance.TitleMessageThreadSafe("minimun allowed value is " + min, tooltip: false, timestamp: false);
                    return;
                }
                Reggy.SetValue("email.check.minutes", minutes);
                // MainWindow.Instance.T itleMessageThreadSafe("Restart program for change to take affect", tooltip: false);
            }
            else
                MinutesTextbox.Text = string.Empty;
        }

        internal static bool AIReady()
        {
            return Reggy.GetBoolValue("agree1") &&
                   Reggy.GetBoolValue("agree2") &&
                   Reggy.GetBoolValue("agree3") &&
                   HaveChatGPTApiKey() &&
                   !string.IsNullOrEmpty(AiService.GetSelectedModel());
        }

        internal static bool AIReady_old()
        {
            if (Reggy.GetBoolValue("agree1") && Reggy.GetBoolValue("agree2") && Reggy.GetBoolValue("agree3"))
                if (HaveChatGPTApiKey())
                    return true;

            if (JanAiReady())
                return true;

            // TODO check if the model is there

            return false;
        }

        internal static bool ChatGPTReady()
        {
            return AIReady();
        }

        internal static bool ChatGPTReady_old()
        {
            var selected = Reggy.GetDoubleValue("apiprovider");
            if (selected == 2)
                // Jan.ai
                return true;

            if (Reggy.GetBoolValue("agree1") && Reggy.GetBoolValue("agree2") && Reggy.GetBoolValue("agree3"))
                if (HaveChatGPTApiKey())
                    return true;
            return false;
        }

        internal static bool JanAiReady()
        {
            var model = Reggy.GetStringValue("janaimodel");
            return !string.IsNullOrEmpty(model);
        }

        protected void OpenChatGPTLink(object sender, RoutedEventArgs e)
        {
            Navigate2("https://platform.openai.com/account/api-keys");
        }

        protected void OpenGmailHelpLink(object sender, RoutedEventArgs e)
        {
            Navigate2("https://gerrysapps.com/hardmail/gmail.html");
        }


        protected void OpenDeepLink(object sender, RoutedEventArgs e)
        {
            Navigate2("https://platform.deepseek.com");
        }

        protected void OpenJanAILink(object sender, RoutedEventArgs e)
        {
            Navigate2("https://jan.ai");
        }

        protected void OpenRouterLink(object sender, RoutedEventArgs e)
        {
            Navigate2("https://openrouter.ai");
        }

        protected void OpenOpenRouterModelsLink(object sender, RoutedEventArgs e)
        {
            Navigate2("https://openrouter.ai/models");
        }

        protected void Navigate2Faces(object sender, System.Windows.Navigation.RequestNavigateEventArgs e)
        {
            Navigate2("https://developers.google.com/terms/api-services-user-data-policy");
        }

        protected void Navigate2(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = url,
                    UseShellExecute = true
                });
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("An error occurred: " + ex.Message);
                MessageBox.Show("An error occurred: " + ex.Message);
            }
        }

        // this is called when the setup control GETS the focus too for some idiotic reason
        internal void SetupControlLostFocus(object sender, RoutedEventArgs e)
        {
            gptApiLostFocus(sender, e);
            // gptOrgLostFocus(sender, e);
            gptPromptLostFocus(sender, e);
        }

        /* TODO document this somewhere else...?
        Window window = Window.GetWindow(this);
        if (window != null)
            window.Close();
         */

        public async void ActionButtonClicked(EmailAccount ua, Button button)
        {
            var email = ua.addressTextbox.Text;
            var password = ua.passwordTextbox.Password;
            if (email.Length < 5 || !Util.IsEmail(email))
            {
                MessageBox.Show("Please enter a valid email address", "Error");
                return;
            }

            if (button.Content.ToString().Contains("Authorize"))
            {
                bool okay;
                bool outlook = email.ToLower().IndexOf("outlook.com") >= 0 || email.ToLower().IndexOf("live.com") >= 0 || email.ToLower().IndexOf("hotmail.com") >= 0;
                bool brevo = email.ToLower().IndexOf("smtp-brevo.com") >= 0;

                if (brevo)
                {
                    okay = MaleService.ValidateBrevo(email, password);
                    if (okay)
                        goto okay;
                    return;
                }

                if (outlook)
                {
                    MessageBoxResult result = MessageBox.Show($"Okay to open your browser to authorize access to {email}? It is required by Microsoft.",
                          "Please confirm",
                          MessageBoxButton.YesNo,
                          MessageBoxImage.Question);
                    if (result != MessageBoxResult.Yes)
                        return;
                }

                var requireServer = !MaleService.KnownServer(email);
                var gotserverdata = ua.imapTextbox.Text != null && ua.imapPortTextbox.Text != null && ua.smtpTextbox.Text != null && ua.smtpPortTextbox.Text != null &&
                    ua.imapTextbox.Text.Length > 0 && ua.imapPortTextbox.Text.Length > 0 && ua.smtpTextbox.Text.Length > 0 && ua.smtpPortTextbox.Text.Length > 0;

                if (!outlook && requireServer && !gotserverdata)
                {
                    if (ua.AdvancedButton.Content.ToString().IndexOf("Advanced") > -1) // showing Advanced means they haven't clicked it!
                        ua.AdvancedButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); // button click
                    MessageBox.Show("Refer to myezinbox Help for setting up your email provider", "Unknown IMAP/POP/SMTP server details");
                    return;
                }

                Mouse.OverrideCursor = Cursors.Wait;

                if (outlook)
                    okay = await new OutlookService().ValidateAsync(email);
                else
                    okay = MaleService.Validate(email, password, ua.imapTextbox.Text, Util.GetInt(ua.imapPortTextbox.Text), ua.smtpTextbox.Text, Util.GetInt(ua.smtpPortTextbox.Text));

                Mouse.OverrideCursor = Cursors.Arrow;

            okay:
                if (okay)
                {
                    MainWindow.Instance.TitleMessageThreadSafe($"Successfully authorized {email}");
                    ua.passwordGrid.Visibility = Visibility.Collapsed;
                    if (ua.AdvancedButton.Content.ToString().ToLower().Equals("simple"))
                        ua.AdvancedButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
                    // button.Content = RemoveAccount;
                    button.Visibility = Visibility.Collapsed;
                    ua.DeleteAccountButton.Visibility =
                    ua.DefaultSendEmail.Visibility = Visibility.Visible;

                    Reggy.AddEmail(email);
                    var name = ua.usernameTextbox.Text;
                    if (!string.IsNullOrEmpty(name))
                        Reggy.SetValue($"{email}.name", name);
                    PassMan.Save(email, password);
                }
                else
                {
                    MainWindow.Instance.TitleMessageThreadSafe($"Failed to authorize {email}");
                    MessageBox.Show("Account authorization failed, account not added", "Error");
                    return;
                }
            }

            // make sure there is an empty one still
            bool empty = false;
            UIElementCollection uiec = emailAddressStack.Children;
            IEnumerator ie = uiec.GetEnumerator();
            while (ie.MoveNext() && !empty)
            {
                if (ie.Current.GetType() != typeof(EmailAccount))
                    continue; // why would this happen? because there is other stuff (filter)
                ua = (EmailAccount)ie.Current;
                if (ua.addressTextbox.Text.Length == 0)
                    empty = true;
            }

            if (!empty)
            {
                ua = new EmailAccount();
                ua.handler = this;
                ua.passwordGrid.Visibility = ua.serverGrid1.Visibility = ua.serverGrid2.Visibility = ua.serverGrid3.Visibility = ua.serverGrid4.Visibility = Visibility.Collapsed;
                ua.passwordGrid.Visibility = Visibility.Visible;
                uiec.Add(ua);
            }
        }

        public void ChangeDefault(EmailAccount ua, bool ischecked)
        {
            UIElementCollection uiec = emailAddressStack.Children;
            IEnumerator ie = uiec.GetEnumerator();
            while (ie.MoveNext())
            {
                if (ie.Current.GetType() != typeof(EmailAccount))
                    continue;
                EmailAccount that = (EmailAccount)ie.Current;
                if (that.Equals(ua))
                    continue;
                if (string.IsNullOrEmpty(that.addressTextbox.Text))
                    continue;
                if (that.DefaultSendEmail.IsChecked != false)
                    that.DefaultSendEmail.IsChecked = false;
            }
        }

        protected void gptApiLostFocus(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(gptApi.Password))
            {
                string tmp = "HardMailAI";
                Codec codec = new Codec($"{tmp}.apikey");
                var key = codec.Encrypt(gptApi.Password);
                Reggy.SetValue("apikey", key);
            }
        }

        protected void gptPromptLostFocus(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(gptPrompt.Text))
                return;
            Reggy.SetValue($"prompt.chatgpt", gptPrompt.Text);
        }

        protected void AIFromFilterTextChanged(object sender, TextChangedEventArgs e)
        {
            Reggy.SetValue("aifromfilter", AIFromFilterTextbox.Text.Trim());
        }

        protected void AIToFilterTextChanged(object sender, TextChangedEventArgs e)
        {
            Reggy.SetValue("aitofilter", AIToFilterTextbox.Text.Trim());
        }

        protected bool wf = true; // TODO remove?
        protected void ComposeQuill(object sender, RoutedEventArgs e)
        {
            if (wf)
            {
                wf = false;
                return;
            }
        }

        // janAILostKeyboardFocus removed — model is now auto-discovered

        protected void Agree1Checked(object sender, RoutedEventArgs e)
        {
            Reggy.SetValue("agree1", true);
        }

        protected void Agree1Unchecked(object sender, RoutedEventArgs e)
        {
            Reggy.SetValue("agree1", false);
        }

        protected void Agree2Checked(object sender, RoutedEventArgs e)
        {
            Reggy.SetValue("agree2", true);
        }

        protected void Agree2Unchecked(object sender, RoutedEventArgs e)
        {
            Reggy.SetValue("agree2", false);
        }

        protected void Agree3Checked(object sender, RoutedEventArgs e)
        {
            Reggy.SetValue("agree3", true);
        }

        protected void Agree3Unchecked(object sender, RoutedEventArgs e)
        {
            Reggy.SetValue("agree3", false);
        }

        protected void Agree4Checked(object sender, RoutedEventArgs e)
        {
            Reggy.SetValue("agree4", true);
        }

        protected void Agree4Unchecked(object sender, RoutedEventArgs e)
        {
            Reggy.SetValue("agree4", false);
        }

        protected void JanAIMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (janaisettingsarea.Visibility == Visibility.Visible)
                janaisettingsarea.Visibility = Visibility.Collapsed;
            else
                janaisettingsarea.Visibility = Visibility.Visible;
            Reggy.SetValue("newbiemsg", 23);
        }

        protected async void TestOpenAIButtonClick(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(AiService.GetSelectedModel()))
            {
                MessageBox.Show("Please select an OpenRouter model or enter a Custom Model ID in the Settings panel.",
                    "Model required");
                return;
            }

            if (!ChatGPTReady())
            {
                MessageBox.Show("To enable AI you must enter your OpenRouter API key and agree with the terms of use in the Settings panel",
                    "Terms of use");
                return;
            }

            Mouse.OverrideCursor = Cursors.Wait;
            OpenAITestLabel.Visibility = Visibility.Visible;
            OpenAITestLabel.Content = $"One moment please... ({AiService.GetSelectedModel()})";

            _chat = await AiService.CreateAsync();

            var prompt = "You are a helpful assistant";
            var question = "What year was Elvis born";

            string answer = await _chat.AskQuestion(prompt, question, hardmailai: false);
            Mouse.OverrideCursor = Cursors.Arrow;
            OpenAITestLabel.Content = answer;
        }

        protected async void TestOpenAIButtonClick_old(object sender, RoutedEventArgs e)
        {
            if (!ChatGPTReady())
            {
                MessageBox.Show("To enable AI you must enter your API key and agree with the terms of use in the Settings panel (except for Jan.ai)",
                    "Terms of use");
                return;
            }

            Mouse.OverrideCursor = Cursors.Wait;
            OpenAITestLabel.Visibility = Visibility.Visible;
            OpenAITestLabel.Content = "One moment please...";

            // For local providers, discover and display the model
            var selected = (int)Reggy.GetDoubleValue("apiprovider");

            _chat = await AiService.CreateAsync();

            if (selected == 2)
            {
                janAIModelLabel.Content = AiService.LocalModel ?? "(no model found)";
            }

            var prompt = "You are a helpful assistant";
            var question = "What year was Elvis born";

            string answer = await _chat.AskQuestion(prompt, question, hardmailai: false);
            Mouse.OverrideCursor = Cursors.Arrow;
            OpenAITestLabel.Content = answer;
        }

        /*
        protected async void TestJanAIButtonClick(object sender, RoutedEventArgs e)
        {
            Mouse.OverrideCursor = Cursors.Wait;
            var prompt = "You are a helpful assistant";
            var question = "What year was Elvis born";
            _chat = new AiService();
            OpenAITestLabel.Visibility = Visibility.Visible;
            OpenAITestLabel.Content = "One moment please...";
            string answer = await _chat.AskQuestion(prompt, question, hardmailai: false); // HardMailAIQueryCheckbox.IsChecked);
            Mouse.OverrideCursor = Cursors.Arrow;
            OpenAITestLabel.Content = answer;
        }
        */

        protected void UseBiggerFonts(object sender, RoutedEventArgs e)
        {
            if (FontSizeLabel.FontSize > 21)
                return;
            SetFontSize(FontSizeLabel.FontSize + 1, true, true);
        }

        protected void UseSmallerFonts(object sender, RoutedEventArgs e)
        {
            if (FontSizeLabel.FontSize < 8)
                return;
            SetFontSize(FontSizeLabel.FontSize - 1, false, true);
        }

        protected void SetFontSize(double fontsize, bool larger, bool notInitialization)
        {
            this.FontSize = fontsize;
            //JanAILabel.FontSize = larger ? JanAILabel.FontSize + 1 : JanAILabel.FontSize - 1;

            UIElementCollection uiec = emailAddressStack.Children;
            IEnumerator ie = uiec.GetEnumerator();
            while (ie.MoveNext())
            {
                if (ie.Current.GetType() != typeof(EmailAccount))
                    continue; // why would this happen?
                var ua = (EmailAccount)ie.Current;
                ua.SetFontSize(fontsize, larger);
            }

            Reggy.SetValue("fontsize", fontsize);

            string hint = "Hint: emails set their own font sizes. Use Ctrl+ and Ctrl- to increase/decrease font sizes";
            string message = "Please restart the program to fully apply the font size change" + "\n\n" + hint;

            if (notInitialization)
                MainWindow.Instance.FontSice(fontsize);
        }

        protected void InitFonts()
        {
            var fontsize = Reggy.GetDoubleValue("fontsize");
            if (fontsize == 0 || fontsize < 8 || fontsize > 22)
                return;

            int defaul = 12;
            var larger = fontsize > defaul;

            if (larger)
                SetFontSize(fontsize, true, false);
            if (!larger)
                SetFontSize(fontsize, false, false);
        }

        protected void BigButtonsChecked(object sender, RoutedEventArgs e)
        {
        }

        protected void BigButtonsUnchecked(object sender, RoutedEventArgs e)
        {
        }

        protected void FeedbackButtonClick(object sender, RoutedEventArgs e)
        {
            if (MainWindow.Instance.SendMail(FeedbackTextbox.Text))
                FeedbackTextbox.Text = string.Empty;
        }

        protected void ExportSettingsButtonClick(object sender, RoutedEventArgs e)
        {
            new SettingsExport().Export();
        }

        protected void ImportSettingsButtonClick(object sender, RoutedEventArgs e)
        {
            new SettingsExport().Import();
        }

        protected void ColorPickerMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is Border border)
            {
                var selectedColor = border.Background;
                var name = border.Name;
                switch (name)
                {
                    case "BackColor1":
                        selectedColor = Brushes.AliceBlue;
                        break;
                    case "BackColor2":
                        selectedColor = (SolidColorBrush)new BrushConverter().ConvertFromString("#FFF9E0");
                        break;
                    case "BackColor3":
                        selectedColor = (SolidColorBrush)new BrushConverter().ConvertFromString("#EEFFEE");
                        break;
                    case "BackColor4":
                        selectedColor = Brushes.WhiteSmoke;
                        break;
                    case "BackColor5":
                        selectedColor = Brushes.White;
                        break;
                    case "BackColor6":
                        selectedColor = (SolidColorBrush)new BrushConverter().ConvertFromString("#ddddff");
                        break;
                    default:
                        selectedColor = Brushes.DarkOrange;
                        break;
                }
                //Application.Current.MainWindow.Background = selectedColor;
                //MainWindow.Instance.Background = selectedColor;
                MainWindow.Instance.emailListControl.Background = selectedColor;
                MainWindow.Instance.Background = selectedColor;
                SaveSelectedColor(selectedColor);
            }
        }

        protected void SaveSelectedColor(Brush selectedColor)
        {
            Reggy.SetValue("backcolor", selectedColor.ToString());

            // TODO use properties?
            //            Properties.Settings.Default.BackgroundColor = selectedColor.ToString();
            //            Properties.Settings.Default.Save();
        }

        public static string LoadSelectedColor()
        {
            var savedColor = Reggy.GetStringValue("backcolor");
            //          var savedColor = Properties.Settings.Default.BackgroundColor;
            if (!string.IsNullOrEmpty(savedColor))
            {
                // MainWindow.Instance.emailListControl.Background = (Brush)new BrushConverter().ConvertFromString(savedColor);
                // TODO use properties?
                //                Application.Current.MainWindow.Background = (Brush)new BrushConverter().ConvertFromString(savedColor);
            }
            return savedColor;
        }

        private void _apiPickerSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            int selected = AiService.OpenRouterProviderIndex;
            string tmp = "HardMailAI";
            var encryptedkey = Reggy.GetStringValue($"apikey.{selected}");
            if (!string.IsNullOrEmpty(encryptedkey))
            {
                var codec = new Codec($"{tmp}.apikey");
                this._apiKey.Password = codec.Decrypt(encryptedkey) ?? string.Empty;
            }
            else
                this._apiKey.Password = string.Empty;

            Reggy.SetValue("apiprovider", selected);
            AISelectionChanged(selected);
        }

        private void _apiPickerSelectionChanged_old(object sender, SelectionChangedEventArgs e)
        {
            // this code demos how to use some methods in Reggy
            /*
            var encrypted = Reggy.GetStringValue($"apikey.{_ apiPicker.SelectedIndex}");
            var codec = new Codec($"{tmp}.apikey");
            this._ apiKey.Password = codec.Decrypt(encrypted);

            var selected = Reggy.GetDoubleValue("apiprovider");
            if (selected != 0)
                _ apiPicker.SelectedIndex = (int)selected;
            _ apiPicker.SelectionChanged += _apiPickerSelectionChanged;
            */

            var selected = (sender as ComboBox).SelectedIndex;


            if (selected != 2)
            {
                string tmp = "HardMailAI";
                var encryptedkey = Reggy.GetStringValue($"apikey.{(selected == 4 ? 3 : 3)}"); // openrouter trick  
                if (!string.IsNullOrEmpty(encryptedkey))
                {
                    var codec = new Codec($"{tmp}.apikey");
                    this._apiKey.Password = codec.Decrypt(encryptedkey);
                }
                else
                    this._apiKey.Password = string.Empty;
            }

            Reggy.SetValue("apiprovider", selected); // openrouter trick not needed

            AISelectionNotice.Visibility = Visibility.Visible;
            AISelectionChanged(selected);

            /*
            switch (selected)
            {
                case 0: // openai
                    AISelectionNotice.Content = "OpenAI has a decent TOS, powerful processing, and reasonable rates.";
                    _apikeyLabel.Content = "API Key";
                    TermsArea.Visibility = _apiKey.Visibility = _apikeyLabel.Visibility = Visibility.Visible;
                    _uri.Visibility = Visibility.Collapsed;
                    break;
                case 1: // d eepseek
                    AISelectionNotice.Content = "D eepSeek's terms do not respect you or your privacy. Use with extreme caution.";
                    _apikeyLabel.Content = "API Key";
                    TermsArea.Visibility = _apiKey.Visibility = _apikeyLabel.Visibility = Visibility.Visible;
                    _uri.Visibility = Visibility.Collapsed;

                    MessageBox.Show(AISelectionNotice.Content.ToString(), "Warning...");
                    break;
                c ase 2: // janai
                    AISelectionNotice.Content = "Use of Jan.AI requires a running Jan.AI server with considerable resources";
                    _apikeyLabel.Content = "URI:";
                    _apiKey.Visibility = _apikeyLabel.Visibility = TermsArea.Visibility = Visibility.Collapsed;
                    _uri.Visibility = Visibility.Visible;
                    break;
            }
            */
        }

        private void AISelectionChanged(int selected)
        {
            _apikeyLabel.Content = "OpenRouter API Key:";
            janaisettingsarea.Visibility = Visibility.Collapsed;
            ApiCredTextblock.Visibility =
                JanCredTextblock.Visibility = DeepCredTextblock.Visibility = _uri.Visibility = Visibility.Collapsed;
            OpenRouterCredTextblock.Visibility = Visibility.Visible;
            TermsArea.Visibility = _apiKey.Visibility = _apikeyLabel.Visibility = Visibility.Visible;
            UpdateModelNotice();
        }

        private void AISelectionChanged_old(int selected)
        {
            _apikeyLabel.Content = "API Key";
            //JanAILabel.Visibility = 
            janaisettingsarea.Visibility = Visibility.Collapsed;
            switch (selected)
            {
                case 0: // openai
                    AISelectionNotice.Content = "OpenAI has a good TOS, powerful processing (gpt-5-mini), and reasonable rates.";
                    ApiCredTextblock.Visibility = Visibility.Visible;
                    OpenRouterCredTextblock.Visibility = Visibility.Collapsed;
                    TermsArea.Visibility = _apiKey.Visibility = _apikeyLabel.Visibility = Visibility.Visible;
                    JanCredTextblock.Visibility = DeepCredTextblock.Visibility = _uri.Visibility = Visibility.Collapsed;
                    break;
                case 1: // deepseek
                    AISelectionNotice.Content = "DeepSeek's terms do not respect your privacy. Use with caution.";
                    DeepCredTextblock.Visibility =
                        TermsArea.Visibility = _apiKey.Visibility = _apikeyLabel.Visibility = Visibility.Visible;
                    OpenRouterCredTextblock.Visibility = JanCredTextblock.Visibility = ApiCredTextblock.Visibility =
                        _uri.Visibility = Visibility.Collapsed;
                    break;
                case 2: // janai
                    _apikeyLabel.Content = "URI:";
                    AISelectionNotice.Content = "Refer to Jan.AI or LM Studio documentation for running a Local API Server";
                    JanCredTextblock.Visibility = _uri.Visibility = _apikeyLabel.Visibility = Visibility.Visible;
                    OpenRouterCredTextblock.Visibility =
                        DeepCredTextblock.Visibility = ApiCredTextblock.Visibility =
                        _apiKey.Visibility = TermsArea.Visibility = Visibility.Collapsed;
                    // JanAILabel.Visibility = 
                    janaisettingsarea.Visibility = Visibility.Visible;
                    break;
                case 3: // open router free
                    ApiCredTextblock.Visibility = Visibility.Collapsed;
                    OpenRouterCredTextblock.Visibility = Visibility.Collapsed;
                    AISelectionNotice.Content = "OpenRouter supports free models (automatically choosen)";
                    //if (selected == 4)
                    //    AISelectionNotice.Content = "OpenRouter supports free models, using x-ai/grok-4-fast";
                    OpenRouterCredTextblock.Visibility = Visibility.Visible;
                    TermsArea.Visibility = _apiKey.Visibility = _apikeyLabel.Visibility = Visibility.Visible;
                    ApiCredTextblock.Visibility =
                        JanCredTextblock.Visibility = DeepCredTextblock.Visibility = _uri.Visibility = Visibility.Collapsed;
                    break;
            }
        }

        internal static bool HaveChatGPTApiKey()
        {
            var encrypted = Reggy.GetStringValue($"apikey.{AiService.OpenRouterProviderIndex}");
            return !string.IsNullOrEmpty(encrypted);
        }

        internal static bool HaveChatGPTApiKey_old()
        {
            var selected = (int)Reggy.GetDoubleValue($"apiprovider");
            if (selected == 2)
                return true;

            // openrouter trick
            if (selected == 4)
                selected = 3;

            var encrypted = Reggy.GetStringValue($"apikey.{selected}");
            return !string.IsNullOrEmpty(encrypted);
            //                _  apiPicker.SelectedIndex = (int)selected;
            //           _ apiPicker.SelectionChanged += _apiPickerSelectionChanged;

        }

        internal void _apiKeyLostFocus(object sender, RoutedEventArgs e)
        {
            int selected = AiService.OpenRouterProviderIndex;
            var password = _apiKey.Password;
            if (string.IsNullOrEmpty(password))
            {
                Reggy.Delete("apikey");
                Reggy.Delete($"apikey.{selected}");
                return;
            }

            string tmp = "HardMailAI";
            Codec codec = new Codec($"{tmp}.apikey");
            Reggy.SetValue($"apikey.{selected}", codec.Encrypt(_apiKey.Password));
            Reggy.SetValue("apiprovider", selected);
        }

        internal void _apiKeyLostFocus_old(object sender, RoutedEventArgs e)
        {
            var password = _apiKey.Password;
            if (string.IsNullOrEmpty(password))
            {
                Reggy.Delete("apikey");
                Reggy.Delete($"apikey.{_apiPicker.SelectedIndex}");
                return;
            }

            string tmp = "HardMailAI";
            Codec codec = new Codec($"{tmp}.apikey");
            Reggy.SetValue($"apikey.{_apiPicker.SelectedIndex}", codec.Encrypt(_apiKey.Password));
            Reggy.SetValue("apiprovider", _apiPicker.SelectedIndex);
        }

        protected void _uriLostFocus(object sender, RoutedEventArgs e)
        {
            var url = _uri.Text.Trim();
            if (!string.IsNullOrEmpty(url))
            {
                Reggy.SetValue("janaiserverurl", url);
            }
        }

        private void InitLabels()
        {
            LabelsListBox.Items.Clear();
            string labelsStr = Reggy.GetStringValue("labels") ?? "";
            var labels = labelsStr.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            var sorted = new List<string>();
            foreach (var label in labels)
            {
                var trimmed = label.Trim();
                if (!string.IsNullOrEmpty(trimmed) &&
                    !sorted.Exists(l => string.Equals(l, trimmed, StringComparison.OrdinalIgnoreCase)))
                {
                    sorted.Add(trimmed);
                }
            }
            sorted.Sort(StringComparer.CurrentCultureIgnoreCase);
            foreach (var label in sorted)
            {
                LabelsListBox.Items.Add(label);
            }
        }

        private void AddLabel()
        {
            string label = NewLabelTextbox.Text.Replace(",", "").Replace("'", "").Trim();
            if (string.IsNullOrEmpty(label))
            {
                return;
            }

            var list = new List<string>();
            bool exists = false;
            foreach (var item in LabelsListBox.Items)
            {
                string existing = item.ToString();
                list.Add(existing);
                if (string.Equals(existing, label, StringComparison.OrdinalIgnoreCase))
                {
                    exists = true;
                }
            }

            if (!exists)
            {
                list.Add(label);
                list.Sort(StringComparer.CurrentCultureIgnoreCase);
                LabelsListBox.Items.Clear();
                foreach (var item in list)
                {
                    LabelsListBox.Items.Add(item);
                }
                SaveLabels();
            }

            NewLabelTextbox.Text = string.Empty;
        }

        private void SaveLabels()
        {
            var list = new List<string>();
            foreach (var item in LabelsListBox.Items)
            {
                list.Add(item.ToString());
            }
            list.Sort(StringComparer.CurrentCultureIgnoreCase);
            string labelsStr = string.Join(",", list);
            Reggy.SetValue("labels", labelsStr);
        }

        protected void AddLabelButtonClick(object sender, RoutedEventArgs e)
        {
            AddLabel();
        }

        protected void NewLabelTextboxPreviewTextInput(object sender, TextCompositionEventArgs e)
        {
            if (e.Text.Contains('\''))
            {
                e.Handled = true;
            }
        }

        protected void NewLabelTextboxTextChanged(object sender, TextChangedEventArgs e)
        {
            if (NewLabelTextbox.Text.Contains('\''))
            {
                int caret = NewLabelTextbox.CaretIndex;
                string beforeCaret = NewLabelTextbox.Text.Substring(0, Math.Min(caret, NewLabelTextbox.Text.Length));
                int removedBeforeCaret = beforeCaret.Length - beforeCaret.Replace("'", "").Length;
                NewLabelTextbox.Text = NewLabelTextbox.Text.Replace("'", "");
                NewLabelTextbox.CaretIndex = Math.Max(0, caret - removedBeforeCaret);
            }
        }

        protected void NewLabelTextboxKeyDown(object sender, KeyEventArgs e)
        {
            if (e.Key == Key.Enter)
            {
                AddLabel();
                e.Handled = true;
            }
        }

        protected void DeleteLabelButtonClick(object sender, RoutedEventArgs e)
        {
            var selectedItem = LabelsListBox.SelectedItem;
            if (selectedItem != null)
            {
                LabelsListBox.Items.Remove(selectedItem);
                SaveLabels();
            }
        }
    }
}
