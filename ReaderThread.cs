using System;
using System.Threading;

namespace HardMail
{
    internal class DeleteThread
    {
        private string _email;
        private string _messageId;

        internal DeleteThread(string email, string mid)
        {
            if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(mid))
                return;
            this._email = email;
            this._messageId = mid;
            new Thread(ThreadProc).Start();
        }

        private void ThreadProc()
        {
            MaleService.DeleteMessage(_email, _messageId);
        }
    }

    internal class ReaderThread
    {
        internal static int threadcount = 0;

        internal string email;
        internal bool spam = false;
        internal int? lastrowid; // this is used to know which emails to read from the database on refresh
        string _password;

        // these are for finished, but so the what? just use mainwindow.instance instead
        internal event EventHandler? ReaderFinishedEvent;

        // do not(?) do anything GUI related, seems to cause the threads to block or something
        internal void run(string email, string password, int? lastrowid, bool spam)
        {
            this.email = email;
            this._password = password;
            this.lastrowid = lastrowid;
            this.spam = spam;

            new Thread(_Reader).Start();
        }

        private void _Reader()
        {
            try
            {
                MaleService.ReadEmails(email, _password);
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("Problem downloading emails " + ex.Message);
            }

            try
            {
                threadcount--;
                if (!spam && ReaderFinishedEvent != null)
                    ReaderFinishedEvent(this, EventArgs.Empty);
            }
            catch (Exception ex)
            {
                Logger.Instance.Error("Problem processing new emails " + ex.Message);
            }
        }
    }
}
