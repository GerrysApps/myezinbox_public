using System;
using System.Windows;
using System.Windows.Media.Imaging;

namespace HardMail
{
    public partial class AddressesWindow : Window
    {
        internal static AddressesWindow Instance = null;

        public AddressesWindow()
        {
            InitializeComponent();
            Instance = this;
            WindowStyle = WindowStyle.ToolWindow;
            this.Icon = new BitmapImage(new Uri("pack://application:,,,/images/_address-book.color.png"));

            int w, h;
            Reggy.GetSize("addrwin", out w, out h);
            if (w > 0 && w < 5000)
                this.Width = w;
            if (h > 0 && h < 5000)
                this.Height = h;
        }

        protected void Window_Loaded(object sender, RoutedEventArgs e)
        {
            this.SizeChanged += WindowSizeChanged;
        }

        protected void WindowSizeChanged(object sender, SizeChangedEventArgs e)
        {
            if (this.ActualWidth > 0)
                Reggy.SaveSize("addrwin", (int)this.ActualWidth, (int)this.ActualHeight);
        }

        protected void WindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            Instance = null;
        }
    }
}
