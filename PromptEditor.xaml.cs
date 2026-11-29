using System;
using System.Windows;
using System.Windows.Controls;

namespace HardMail
{
    public partial class PromptEditor : UserControl
    {
        private string _currentPrompt;
        private bool _result, _grammerly = false;

        public event Action<bool, string>? Closed;

        public PromptEditor(bool read)
        {
            InitializeComponent();
            string _defaultPrompt = AiService.vulcan;
            var savedPrompt = Reggy.GetStringValue("read.prompt");
            if (!read)
            {
                _grammerly = true;
                _defaultPrompt = AiService.grammerly;
                savedPrompt = Reggy.GetStringValue("grammerly.prompt");
            }

            _currentPrompt = string.IsNullOrEmpty(savedPrompt) ? _defaultPrompt : savedPrompt;
            PromptTextBox.Text = _currentPrompt;
        }

        public string Prompt => _currentPrompt;
        public bool Result => _result;

        private void Apply_Click(object sender, RoutedEventArgs e)
        {
            _currentPrompt = PromptTextBox.Text;
            if (_grammerly)
                Reggy.SetValue("grammerly.prompt", _currentPrompt);
            else
                Reggy.SetValue("read.prompt", _currentPrompt);
                _result = true;
            ClosePopup();
        }

        private void Cancel_Click(object sender, RoutedEventArgs e)
        {
            _result = false;
            ClosePopup();
        }

        //private void OverwriteDefault_Click(object sender, RoutedEventArgs e)
        //{
        //    _defaultPrompt = OpenAI.vulcan;
        //}

        private void RestoreDefault_Click(object sender, RoutedEventArgs e)
        {
            _currentPrompt = AiService.vulcan;
            PromptTextBox.Text = _currentPrompt;
        }

        private void ClosePopup()
        {
            Closed?.Invoke(_result, _currentPrompt);
            if (this.Parent is Panel parentPanel)
                parentPanel.Children.Remove(this);
        }
    }
}