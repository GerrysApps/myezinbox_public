
using System;
using System.IO;

namespace HardMail
{
    public class Logger
    {
        static public readonly Logger Instance = new Logger();

        public enum Level { Debug, Info, Error };

        private StreamWriter stream_ = null;

        private string prefix_ = "Log";
        private string logName_ = string.Empty;
        private bool showExc = true;	// display an exception 1 time only
        private bool flush = true;

        private void Init()
        {
            // logName_ = "program_log.txt";

            var today = DateTimeOffset.Now;
            var day = string.Empty;
            var tom = string.Empty;
            switch (today.DayOfWeek)
            {
                case DayOfWeek.Sunday: 
                    day = "Sun";
                    tom = "Mon";
                    break;
                case DayOfWeek.Monday: 
                    day = "Mon"; 
                    tom = "Tue";
                    break;
                case DayOfWeek.Tuesday: 
                    day = "Tue"; 
                    tom = "Wed";
                    break;
                case DayOfWeek.Wednesday: 
                    day = "Wed"; 
                    tom = "Thu";
                    break;
                case DayOfWeek.Thursday: 
                    day = "Thu"; 
                    tom = "Fri";
                    break;
                case DayOfWeek.Friday: 
                    day = "Fri"; 
                    tom = "Sat";
                    break;
                case DayOfWeek.Saturday: 
                    day = "Sat"; 
                    tom = "Sun";
                    break;
            }

            try
            {
                // string root = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
                // root += @"\OrangeSoftware.net\p'kee";
                // logName_ += DateTime.Now.Year.ToString() + string.Format("{0:00}", DateTime.Now.Month) + string.Format("{0:00}", DateTime.Now.Day);
                // logName_ += $".{day}.txt";

                logName_ = $"{Util.MyFolder()}log.{day}.txt";
                stream_ = new StreamWriter(logName_, append: true);

                // now we removed tomorrows log cause it is 6 days old
                var oldlog = $"{Util.MyFolder()}log.{tom}.txt";
                if (File.Exists(oldlog ))
                    File.Delete(oldlog );
            }
            catch (Exception)
            {
                // continue on...
            }

            if (stream_ == null)
                try
                {
                    logName_ = prefix_ + ".txt";
                    stream_ = new StreamWriter(logName_, true);
                }
                catch (Exception)
                {
                    //                    if (!warned)
                    //                       System.Windows.Forms.MessageBox.Show("Failed to open log file: " + logName_);
                    //                  warned = true;
                }
        }

        internal static string Path()
        {
            if (Instance.stream_ == null)
                Instance.Init();
            Flush();
            return Instance.logName_;
        }

        internal void ViewLog()
        {
            try
            {
                if (stream_ == null)
                    Init();
                Close();
                /*
				String tmp = @System.Windows.Forms.Application.UserAppDataPath + "\\Log.txt";
				if (File.Exists(tmp))
					File.Delete(tmp);
				File.Copy(logName_, tmp);
				System.Diagnostics.Process.Start("Notepad.exe", tmp);
                */
                Init();
            }
            catch (Exception)
            {
                //System.Windows.Forms.MessageBox.Show(ex.ToString());
            }
        }

        internal void Debug(string str)
        {
#if DEBUG
            Right(Level.Debug, str);
#endif
        }

        internal void Error(string str)
        {
            Right(Level.Error, str);
        }

        internal void Info(string str)
        {
            Right(Level.Info, str);
        }

        private void Right(Level level, string str)
        {
            try
            {
                lock (this)
                {
                    if (stream_ == null)
                        Init();
                    if (stream_ == null)
                        return;

                    var timestamp = 
                        string.Format("{0:00}", DateTime.Now.Hour) +
                        ":" + string.Format("{0:00}", DateTime.Now.Minute) +
                        ":" + string.Format("{0:00}", DateTime.Now.Second) +
                        "." + string.Format("{0000}", DateTime.Now.Millisecond) +
                        " " + level.ToString() + " ";

                    System.Diagnostics.Debug.Write(timestamp);
                    System.Diagnostics.Debug.WriteLine(str);

                    stream_.Write(timestamp);
                    stream_.WriteLine(str);

                    if (flush || level == Level.Error)
                        stream_.Flush();
                }
            }
            catch (Exception)
            {
                if (showExc)
                {
                    //System.Windows.Forms.MessageBox.Show(ex.Message);
                    showExc = false;
                }
            }
        }

        internal void Close()
        {
            if (stream_ == null)
                return;
            try
            {
                stream_.Close();
                stream_ = null;
            }
            catch (Exception)
            {
            }
        }

        internal static void Flush()
        {
            if (Instance.stream_ == null)
                return;
            Instance.stream_.Flush();
        }
    }
}
