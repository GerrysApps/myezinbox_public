using System;
using System.Windows;
using System.Windows.Media.Imaging;

namespace HardMail
{
    public partial class SettingsWindow : Window
    {
        internal static SettingsWindow Instance = null;

        public SettingsWindow()
        {
            InitializeComponent();
            Instance = this;

            // WindowStyle = WindowStyle.ToolWindow; // oct 13: why does toolwindow not have an icon?
 // dec 25
            WindowStyle = WindowStyle.ToolWindow;
            this.Icon = new BitmapImage(new Uri("pack://application:,,,/images/_settings.png"));

            int w, h;
            Reggy.GetSize("setwin", out w, out h);
            if (w > 0 && w < 5000)
                this.Width = w;
            if (h > 0 && h < 5000)
                this.Height = h;
            /*
            if (x > 0 && x < 5000)
                this.Left = x;
            if (y > 0 && y < 5000)
                this.Top = y;
             */
        }

        internal void OpenMyEmailAddress()
        {
            setupControlDude.emailAddressStack.Visibility = System.Windows.Visibility.Visible;
// may 10            setupControlDude.gmailHelpTextblock.Visibility = System.Windows.Visibility.Visible;
        }

            /*
        void WindowStateChanged(object sender, EventArgs e)
        {
            if (this.WindowState == WindowState.Minimized)
                _minimized = true;
            else
                _minimized = false;

            if (this.WindowState == WindowState.Maximized)
                _maximized = true;
            else
                _maximized = false;
        }

            */

        protected void WindowLocationChanged(object sender, EventArgs e)
        {
        }

        protected void WindowSizeChanged(object sender, SizeChangedEventArgs e)
        {
            // if (_minimized || _maximized) return;
            if (this.ActualWidth > 0)
                Reggy.SaveSize("setwin", (int)this.ActualWidth, (int)this.ActualHeight);
        }

        protected void WindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            Instance = null;
        }

        internal void ShowYourself()
        {
            //this.Topmost = true;
            //this.Topmost = false;
        }
    }
}
