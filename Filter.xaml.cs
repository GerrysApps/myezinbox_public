using System;
using System.Windows.Controls;

#nullable disable
namespace HardMail
{
	public partial class FilterControl : UserControl
	{
        public EmailListControl emaillist { get; set; } = null;

        private DateTime? oldFrom;
        private DateTime? oldTo;

        private bool pauseHandlers = false;

        public FilterControl()
		{
			InitializeComponent();
            if (Util.InDebugMode())
            {
                // this.Background = Brushes.Black;
            }
            _dpFrom.DisplayDate = DateTime.Today.AddDays(-30);
            _dbTo.DisplayDate = DateTime.Today.AddDays(1).AddMilliseconds(-1); // give up trying to get end of day?

			_dpFrom.SelectedDate = _dpFrom.DisplayDate;
			_dbTo.SelectedDate = _dbTo.DisplayDate;

            oldFrom = _dpFrom.SelectedDate;
            oldTo = _dbTo.SelectedDate;

            _dpFrom.SelectedDateChanged += DatumChanged;
            _dbTo.SelectedDateChanged += DatumChanged;
        }

        private void DatumChanged(object? sender, SelectionChangedEventArgs e)
        {
            long nf = Util.date2Unix(_dpFrom.SelectedDate!.Value);
            long nt = Util.date2Unix(_dbTo.SelectedDate!.Value);
            if (nf > nt)
                return;
            if (pauseHandlers)
                return;
            this.emaillist.DateRangeChanged(oldFrom, _dpFrom.SelectedDate, oldTo, _dbTo.SelectedDate);
            oldFrom = _dpFrom.SelectedDate;
            oldTo = _dbTo.SelectedDate;
        }

        protected void days1_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            daysClick(-1);
        }

        protected void days7_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            daysClick(-7);
        }

        protected void days30_Click(object sender, System.Windows.RoutedEventArgs e)
        {
            daysClick(-30);
        }

        protected void ClearClick(object sender, System.Windows.RoutedEventArgs e)
        {
            MyDoubleClick(null, null);
            MainWindow.Instance.FilterButtonClick(sender, e);
        }

        private void daysClick(int days)
        {
            pauseHandlers = true;
			_dpFrom.DisplayDate = DateTime.Today.AddDays(days);
            _dbTo.DisplayDate   = DateTime.Today.AddDays(1).AddMilliseconds(-1); // give up trying to get end of day

			_dpFrom.SelectedDate = _dpFrom.DisplayDate;
			_dbTo.SelectedDate = _dbTo.DisplayDate;
            pauseHandlers = false;

            DatumChanged(null, null);
        }

        protected void MyDoubleClick(object sender, System.Windows.Input.MouseButtonEventArgs e)
        {
            fromTextbox.Text =
            toTextbox.Text =
            subjectTextbox.Text =
            bodyTextbox.Text = string.Empty;
            daysClick(-30);
        }
    }
}
