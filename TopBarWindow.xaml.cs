using System;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media.Imaging;

namespace HardMail
{
    public partial class TopBarWindow : Window
    {
        private const int pooper = 1999;
        private System.Timers.Timer fadetimer = new System.Timers.Timer(pooper);

        internal MainWindow? mwa;

        public TopBarWindow()
        {
            InitializeComponent();
// omfg!!            this.Icon = new BitmapImage(new Uri("pack://application:,,,/Resources/mailbox.ico"));
        }

        protected void TopbarLoaded(object sender, RoutedEventArgs e)
        {
            this.fadetimer.Elapsed += (sender, args) =>
            {
                FadeAway();
            };
        }

        private async void FadeAway()
        {
            try
            {
                // run on the main UI thread
                if (this.fadetimer.Interval == pooper)
                {
                    this.fadetimer.Stop();
                    this.fadetimer.Interval = 50;
                    this.fadetimer.Start();
                }
                await Dispatcher.Invoke(async () =>
                {
                    mainToolbar.FadeToolbar.Opacity -= 0.04; // go slow so looks smooth
                    if (mainToolbar.FadeToolbar.Opacity < 0.61) // was 0.21 but that is pretty faded
                        fadetimer.Stop();
                });
            }
            catch(Exception ex)
            {
            }
        }

        protected void TopbarWindowMouseMove(object sender, MouseEventArgs e)
        {
            mwa.FoodbarMouseMove(sender, e);
        }

        protected void TopbarMouseEnter(object sender, MouseEventArgs e)
        {
            this.fadetimer.Stop();
            mainToolbar.FadeToolbar.Opacity = 1.0;
        }

        protected void TopbarMouseLeave(object sender, MouseEventArgs e)
        {
            this.fadetimer.Interval = pooper;
            this.fadetimer.Start();
        }
    }
}
