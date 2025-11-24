using System.Windows;
using OpcPlcConnector.ViewModels;

namespace OpcPlcConnector.Views
{
    /// <summary>
    /// 主窗口 - 带导航框架
    /// </summary>
    public partial class MainWindow : Window
    {
        private readonly MainViewModel _viewModel;

        public MainWindow()
        {
            InitializeComponent();
            System.Diagnostics.Debug.WriteLine("🏗️ MainWindow 构造函数开始");

            try
            {
                // 从 App 获取 ViewModel
                var app = Application.Current as App;
                if (app?.MainViewModel != null)
                {
                    _viewModel = app.MainViewModel;
                    DataContext = _viewModel;

                    // 初始化导航服务
                    _viewModel.InitializeNavigation(MainFrame);

                    // 监听导航事件，隐藏/显示欢迎面板
                   

                    System.Diagnostics.Debug.WriteLine("✅ MainWindow 初始化完成");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("❌ 无法获取 MainViewModel");
                }
            }
            catch (System.Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ MainWindow 初始化异常: {ex.Message}");
                MessageBox.Show($"窗口初始化失败: {ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}