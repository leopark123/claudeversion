using System.Windows;
using OpcPlcConnector.Models;
using OpcPlcConnector.ViewModels;
using OpcPlcConnector.Views;
using OpcPlcConnector.Views.Dialogs;

namespace OpcPlcConnector.Services
{
    public class DialogService : IDialogService
    {
        public void ShowConfigurationWindow()
        {
            // 需要在 App.xaml.cs 中注入 ViewModel，这里仅做展示
            // 实际项目建议使用 IOC 容器传递 VM
            var app = Application.Current as App;
            var vm = new ConfigurationViewModel(app.DbManager, app.PlcManager, this);
            var win = new ConfigurationWindow { DataContext = vm };
            win.ShowDialog();
        }

        public void ShowAnalysisWindow()
        {
            var app = Application.Current as App;
            var vm = new AnalysisViewModel(app.DbManager);
            var win = new AnalysisWindow { DataContext = vm };
            win.Show();
        }

        public bool ShowDeviceEditDialog(Device device)
        {
            var dlg = new DeviceEditDialog(device);
            return dlg.ShowDialog() == true;
        }

        public bool ShowTagEditDialog(TagConfiguration tag, int deviceId, PlcCommunicationManager plc)
        {
            var dlg = new TagEditDialog(tag, deviceId, plc);
            return dlg.ShowDialog() == true;
        }

        public string ShowInputDialog(string title, string prompt)
        {
            var dlg = new InputDialog(title, prompt);
            return dlg.ShowDialog() == true ? dlg.InputValue : null;
        }

        public void ShowMessage(string message, string title)
        {
            MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);
        }

        public bool ShowConfirm(string message, string title)
        {
            return MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes;
        }
    }
}