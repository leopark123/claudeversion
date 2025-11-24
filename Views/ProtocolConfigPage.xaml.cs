using System.Windows.Controls;
using OpcPlcConnector.ViewModels;

namespace OpcPlcConnector.Views
{
    public partial class ProtocolConfigPage : Page
    {
        public ProtocolConfigPage()
        {
            InitializeComponent();
            System.Diagnostics.Debug.WriteLine("✅ ProtocolConfigPage 已加载");

            // 从App获取服务并创建ViewModel
            var app = System.Windows.Application.Current as App;
            if (app != null)
            {
                DataContext = new ProtocolConfigViewModel(
                    app.PlcManager,
                    app.DbManager,
                    app.DialogService);
                System.Diagnostics.Debug.WriteLine("✅ ProtocolConfigViewModel 已创建");
            }
        }
    }
}