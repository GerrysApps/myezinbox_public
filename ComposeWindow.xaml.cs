using System.Windows;

namespace HardMail
{
    public partial class ComposeWindow : Window
    {
        public ComposeWindow()
        {
            InitializeComponent();
            this.Height = MainWindow.Instance.Height - 25;
            this.Width = MainWindow.Instance.Width - 25;
            _emailView._windowParent = this;
        }

        internal void InitView(PkeeMail reply = null, bool forward = false)
        {
            _emailView._emailTop.SetFrom(Reggy.GetComposeDefault());

            if (reply != null)
                Title = "Reply...";

            System.Timers.Timer timer = new System.Timers.Timer(500);
            timer.Elapsed += (sender, args) =>
            {
                timer.Stop();
                Dispatcher.Invoke(() =>
                {
                    _emailView.Compose(reply, forward);
                });
            };
            timer.Start();
        }
    }
}
