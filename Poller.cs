namespace HardMail
{
    internal class Poller
    {
        private static System.Timers.Timer timer = null;

        internal static void Start()
        {
            var minutes = Reggy.GetDoubleValue("email.check.minutes");
            if (minutes < 2)
                // no polling
                return;

            System.Timers.Timer timer = new System.Timers.Timer(minutes * 60 * 1000); 
            timer.Elapsed += async (sender, args) =>
            {
                Logger.Instance.Info("Checking for email in the background...");
                MainWindow.Instance.GetMailInBackground();
            };
            timer.Start();
        }

        internal static void Stop()
        {
            if (timer != null && timer.Enabled)
                timer.Stop();
            timer = null;
        }
    }
}
