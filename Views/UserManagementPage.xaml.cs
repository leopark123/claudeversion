using System.Windows.Controls;
using OpcPlcConnector.ViewModels;

namespace OpcPlcConnector.Views
{
    /// <summary>
    /// 用户管理页面
    /// </summary>
    public partial class UserManagementPage : Page
    {
        public UserManagementPage()
        {
            InitializeComponent();
            System.Diagnostics.Debug.WriteLine("✅ UserManagementPage 已加载");

            // 从 App 获取服务并创建 ViewModel
            var app = System.Windows.Application.Current as App;
            if (app != null)
            {
                DataContext = new UserManagementViewModel(
                    app.AuthService,
                    app.DialogService);
                System.Diagnostics.Debug.WriteLine("✅ UserManagementViewModel 已创建");
            }
        }
    }
}