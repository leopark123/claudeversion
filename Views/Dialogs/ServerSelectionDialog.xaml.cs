using System.Collections.Generic;
using System.Windows;

namespace OpcPlcConnector.Views.Dialogs
{
    public partial class ServerSelectionDialog : Window
    {
        public List<string> Servers { get; set; }
        public string SelectedServer { get; set; }
        public string Title { get; set; }

        public ServerSelectionDialog(List<string> servers, string title)
        {
            InitializeComponent();

            Servers = servers;
            Title = title;

            DataContext = this;
        }

        private void BtnOk_Click(object sender, RoutedEventArgs e)
        {
            if (!string.IsNullOrEmpty(SelectedServer))
            {
                DialogResult = true;
                Close();
            }
            else
            {
                MessageBox.Show("请选择一个服务器", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            }
        }

        private void BtnCancel_Click(object sender, RoutedEventArgs e)
        {
            DialogResult = false;
            Close();
        }
    }
}






