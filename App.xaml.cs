using System;
using System.Windows;

namespace HardMail
{
    public partial class App : Application
    {

        protected override void OnStartup(StartupEventArgs e)
        {
            Logger.Instance.Info("App Startup");
            try
            {
                base.OnStartup(e);
            }
            catch (Exception ex)
            {
                if (HardMail.MainWindow.Instance != null)
                {
                    Logger.Instance.Info("View log");
                    HardMail.MainWindow.Instance.OpenLog();
                }
                MessageBox.Show("Startup not going so well..." + ex.Message, "Problem...");
            }
        }
    }
}
