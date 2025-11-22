using System.Windows;

namespace OpcPlcConnector.Views.Dialogs
{
    public partial class InputDialog : Window
    {
        public string InputValue => txtInput.Text;
        public InputDialog(string title, string prompt)
        {
            InitializeComponent();
            Title = title;
            lblPrompt.Text = prompt;
        }
        private void BtnOk_Click(object sender, RoutedEventArgs e) => DialogResult = true;
    }
}