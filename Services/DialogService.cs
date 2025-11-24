using Microsoft.Win32;
using OpcPlcConnector.Models;
using OpcPlcConnector.ViewModels;
using OpcPlcConnector.Views;
using OpcPlcConnector.Views.Dialogs;
using System.Windows;

namespace OpcPlcConnector.Services
{
    /// <summary>
    /// 对话框服务实现 - 支持 OPC UA
    /// </summary>
    public class DialogService : IDialogService
    {
        #region 主功能窗口

        /// <summary>
        /// 显示OPC DA配置窗口
        /// </summary>
        public void ShowConfigurationWindow()
        {
            var app = Application.Current as App;
            var vm = new ConfigurationViewModel(app.DbManager, app.PlcManager, this);
            var win = new ConfigurationWindow { DataContext = vm };
            win.ShowDialog();
        }

        /// <summary>
        /// 显示LibPlcTag配置窗口
        /// </summary>
        public void ShowLibPlcTagConfigWindow()
        {
            var app = Application.Current as App;
            var vm = new LibPlcTagConfigViewModel(app.DbManager, app.PlcManager, this);
            var win = new LibPlcTagConfigWindow { DataContext = vm };
            win.ShowDialog();
        }

        /// <summary>
        /// 显示OPC UA配置窗口
        /// </summary>
        public void ShowOpcUaConfigWindow()
        {
            var app = Application.Current as App;
            var vm = new OpcUaConfigViewModel(app.DbManager, app.PlcManager, this);
            var win = new OpcUaConfigWindow { DataContext = vm };
            win.ShowDialog();
        }

        /// <summary>
        /// 显示智能分析窗口
        /// </summary>
        public void ShowAnalysisWindow()
        {
            var app = Application.Current as App;
            var vm = new AnalysisViewModel(app.DbManager);
            var win = new AnalysisWindow { DataContext = vm };
            win.Show();
        }

        /// <summary>
        /// 显示用户管理窗口
        /// </summary>
        public void ShowUserManagementWindow()
        {
            var app = Application.Current as App;
            var vm = new UserManagementViewModel(app.AuthService, this);
            var win = new UserManagementWindow { DataContext = vm };
            win.ShowDialog();
        }

        #endregion

        #region 对话框

        /// <summary>
        /// 显示设备编辑对话框
        /// </summary>
        public bool ShowDeviceEditDialog(Device device)
        {
            var dlg = new DeviceEditDialog(device);
            return dlg.ShowDialog() == true;
        }

        /// <summary>
        /// 显示OPC DA标签编辑对话框
        /// </summary>
        public bool ShowTagEditDialog(TagConfiguration tag, int deviceId, PlcCommunicationManager plc)
        {
            var dlg = new TagEditDialog(tag, deviceId, plc);
            return dlg.ShowDialog() == true;
        }

        /// <summary>
        /// 显示OPC UA标签编辑对话框
        /// </summary>
        public bool ShowOpcUaTagEditDialog(TagConfiguration tag, int deviceId, PlcCommunicationManager plc)
        {
            var vm = new OpcUaTagEditViewModel(tag, deviceId, plc);
            var dlg = new OpcPlcConnector.Views.Dialogs. OpcUaTagEditDialog { DataContext = vm };
            return dlg.ShowDialog() == true;
        }

        /// <summary>
        /// 显示输入对话框
        /// </summary>
        public string ShowInputDialog(string title, string prompt)
        {
            var dlg = new InputDialog(title, prompt);
            return dlg.ShowDialog() == true ? dlg.InputValue : null;
        }

        #endregion

        #region 文件对话框

        /// <summary>
        /// 显示打开文件对话框
        /// </summary>
        public string ShowOpenFileDialog(string filter)
        {
            var dlg = new OpenFileDialog { Filter = filter };
            return dlg.ShowDialog() == true ? dlg.FileName : null;
        }

        /// <summary>
        /// 显示保存文件对话框
        /// </summary>
        public string ShowSaveFileDialog(string filter, string defaultName)
        {
            var dlg = new SaveFileDialog
            {
                Filter = filter,
                FileName = defaultName
            };
            return dlg.ShowDialog() == true ? dlg.FileName : null;
        }

        #endregion

        #region 消息框

        /// <summary>
        /// 显示信息消息框
        /// </summary>
        public void ShowMessage(string message, string title)
        {
            MessageBox.Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);
        }

        /// <summary>
        /// 显示确认对话框
        /// </summary>
        public bool ShowConfirm(string message, string title)
        {
            var result = MessageBox.Show(message, title, MessageBoxButton.YesNo, MessageBoxImage.Question);
            return result == MessageBoxResult.Yes;
        }

        #endregion
    }
}