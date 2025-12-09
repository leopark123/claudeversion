using System.Windows.Controls;
using OpcPlcConnector.ViewModels;

namespace OpcPlcConnector.Views
{
    /// <summary>
    /// DeviceManagementPage.xaml 的交互逻辑
    /// </summary>
    public partial class DeviceManagementPage : Page
    {
        private DeviceManagementViewModel _viewModel;

        public DeviceManagementPage()
        {
            InitializeComponent();
            System.Diagnostics.Debug.WriteLine("✅ DeviceManagementPage 构造函数开始");

            // 从App获取服务并创建ViewModel
            var app = System.Windows.Application.Current as App;
            if (app != null)
            {
                _viewModel = new DeviceManagementViewModel(
                    app.DbManager,
                    app.PlcManager,
                    app.DialogService);

                DataContext = _viewModel;
                System.Diagnostics.Debug.WriteLine("✅ DeviceManagementViewModel 已创建并绑定");
            }
            else
            {
                System.Diagnostics.Debug.WriteLine("❌ 无法获取 App 实例");
            }

            System.Diagnostics.Debug.WriteLine("✅ DeviceManagementPage 初始化完成");
        }
    }
}