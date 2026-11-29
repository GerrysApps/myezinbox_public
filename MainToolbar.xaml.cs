// Copyright (c) 2023 GerrysApps.com All rights reserved.

using System;
using System.Windows.Controls;
using System.Collections.Generic;
using System.Windows.Input;
#nullable disable

namespace HardMail
{
    public class Mailbox
    {
        public string Name { get; set; } = string.Empty;
    }

    public class EmailAddrezz
    {
        public EmailAddrezz(string email)
        {
            Email = email;
        }
        public string Email { get; set; } = string.Empty;
    }

    public partial class MainToolbar : UserControl
    {
        public static string _copyright = "Copyright (c) 2023 - 2025 GerrysApps.com All rights reserved";

        internal static MainToolbar Instance;

        public MainToolbar()
        {
            Instance = this;
            InitializeComponent();

            if (Util.InDebugMode())
            {
                // this.Background = Brushes.Purple;
            }

            EmailSelector.ItemsSource = Dooper(EmailSelector);
            EmailSelector.SelectionChanged += EmailSelectorSelectionChanged;

            MailBoxSelector.ItemsSource = Pooper(MailBoxSelector);
            MailBoxSelector.SelectionChanged += MailboxSelectionChanged;
        }

        static internal List<Mailbox> Pooper(ComboBox combobox)
        {
            List<Mailbox> items = new List<Mailbox>
            {
                new Mailbox() { Name = EmailsTable.Inbox },
                new Mailbox() { Name = EmailsTable.Sent, },
                new Mailbox() { Name = EmailsTable.Drafts, },
                new Mailbox() { Name = EmailsTable.Spam, },
                new Mailbox() { Name = EmailsTable.Deleted, },
            };

            // Add custom labels from Settings (sorted alphabetically)
            string labelsStr = Reggy.GetStringValue("labels") ?? "";
            var rawCustomLabels = labelsStr.Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries);
            var sortedCustomLabels = new List<string>();
            foreach (var label in rawCustomLabels)
            {
                var trimmed = label.Trim();
                if (!string.IsNullOrEmpty(trimmed) &&
                    !items.Exists(m => string.Equals(m.Name, trimmed, StringComparison.OrdinalIgnoreCase)) &&
                    !sortedCustomLabels.Exists(l => string.Equals(l, trimmed, StringComparison.OrdinalIgnoreCase)))
                {
                    sortedCustomLabels.Add(trimmed);
                }
            }
            sortedCustomLabels.Sort(StringComparer.CurrentCultureIgnoreCase);
            foreach (var label in sortedCustomLabels)
            {
                items.Add(new Mailbox() { Name = label });
            }

            combobox.ItemsSource = items;
            combobox.SelectedIndex = 0;
            return items;
        }

        static internal List<EmailAddrezz> Dooper(ComboBox combobox)
        {
            List<Kitty> kitties = Reggy.Kitties();

            List<EmailAddrezz> items = new List<EmailAddrezz>();
            items.Add(new EmailAddrezz("-All-"));

            foreach (Kitty kitt in kitties)
                items.Add(new EmailAddrezz(kitt.email));

            combobox.ItemsSource = items;
            combobox.SelectedIndex = 0;

            // TODO check if one email is the default

            if (items.Count == 0) 
                combobox.Visibility = System.Windows.Visibility.Collapsed;

            return items;
        }

        protected void EmailSelectorSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ComboBox cb = sender as ComboBox;
            EmailAddrezz email = cb.Items[cb.SelectedIndex] as EmailAddrezz;
            MainWindow.Instance.EmailChanged(email);
        }

        protected void MailboxSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            ComboBox cb = sender as ComboBox;
            Mailbox mbox = cb.Items[cb.SelectedIndex] as Mailbox;
            MainWindow.Instance.MailboxChanged(mbox); // TODO don't register handlers in dumb classes, register where they are used, like in MainWindow
        }

        private System.Drawing.Color startColor = System.Drawing.Color.FromArgb(203, 225, 255);
        private System.Drawing.Color endColor = System.Drawing.Color.FromArgb(94, 246, 255);

        /* keep
        internal void MakeColors()
        {
            int numButtons = 6;

            for (int i = 0; i < numButtons; i++)
            {
                int stepSizeR = (endColor.R - startColor.R) / (numButtons - 1);
                int stepSizeG = (endColor.G - startColor.G) / (numButtons - 1);
                int stepSizeB = (endColor.B - startColor.B) / (numButtons - 1);

                int buttonR = startColor.R + i * stepSizeR;
                int buttonG = startColor.G + i * stepSizeG;
                int buttonB = startColor.B + i * stepSizeB;
                SolidColorBrush notlightblue = new SolidColorBrush(Color.FromRgb(251, 255, 237)); // keep 
            }
        }
        */

        protected void MainToolbarKeyDown(object sender, KeyEventArgs e)
        {
            MainWindow.Instance.MainWindowKeyDown(sender, e); // TODO should I do this?
        }

        private void SwapMouseImage(Button butt, bool color)
        {
            /* currently (nov. 27) we don't have icons
            var (image, name) = butt?.Name switch
            {
                "DownloadButton" => (downloadimage, "_download"),
                "ComposeButton" => (composeimage, "_compose"),
                "FilterButton" => (searchimage, "_search"),
                "AddressButton" => (addressimage, "_address-book"),
                "SettingsButton" => (settingsimage, "_settings"),
                "HelpButton" => (helpimage, "_help"),
                _ => ((Image)null, null)
            };

            if (image != null)
                image.Source = IconImages.Get($"images/{name}{(color ? ".color" : "")}.png");
            */
        }

        protected void ButtonMouseEnter(object sender, MouseEventArgs e)
        {
            SwapMouseImage(sender as Button, true);
        }

        protected void ButtonMouseLeave(object sender, MouseEventArgs e)
        {
            SwapMouseImage(sender as Button, false);
        }

        protected void StatusLabelMouseDoubleClick(object sender, MouseButtonEventArgs e)
        {
            StatusLabel.Content = string.Empty;
        }

        internal void SetVersion(string version)
        {
            string copyright = "Copyright (c) 2023 - 2025 GerrysApps.com All rights reserved";
            this.MainLabel.ToolTip = $"   myezinbox {copyright} {version}   ";
        }
    }
}
