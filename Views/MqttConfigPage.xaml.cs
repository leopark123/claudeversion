using System.Windows.Controls;
using OpcPlcConnector.ViewModels;

namespace OpcPlcConnector.Views
{
    /// <summary>
    /// MQTT 配置页面
    /// </summary>
    public partial class MqttConfigPage : Page
    {
        public MqttConfigPage()
        {
            InitializeComponent();
            System.Diagnostics.Debug.WriteLine("✅ MqttConfigPage 已加载");

            // 从 App 获取服务并创建 ViewModel
            var app = System.Windows.Application.Current as App;
            if (app != null)
            {
                var viewModel = new MqttConfigViewModel(
                    app.MqttService,
                    app.DialogService);

                // 设置 DataContext 给整个 Page（会传递给内部的 MqttConfigView）
                DataContext = viewModel;

                System.Diagnostics.Debug.WriteLine("✅ MqttConfigViewModel 已创建");
            }
        }
    }
}