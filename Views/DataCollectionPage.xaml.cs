using System.Collections.Specialized;
using System.Windows.Controls;
using OpcPlcConnector.ViewModels;

namespace OpcPlcConnector.Views
{
    /// <summary>
    /// DataCollectionPage.xaml 的交互逻辑
    /// </summary>
    public partial class DataCollectionPage : Page
    {
        private DataCollectionViewModel _viewModel;

        public DataCollectionPage()
        {
            InitializeComponent();
            System.Diagnostics.Debug.WriteLine("✅ DataCollectionPage 构造函数开始");

            // 从App获取服务并创建ViewModel
            var app = System.Windows.Application.Current as App;
            if (app != null)
            {
                _viewModel = new DataCollectionViewModel(
                    app.PlcManager,
                    app.CollectionService,
                    app.DbManager,
                    app.DialogService);

                DataContext = _viewModel;
                System.Diagnostics.Debug.WriteLine("✅ DataCollectionViewModel 已创建并绑定");

                // 绑定日志自动滚动
                _viewModel.Logs.CollectionChanged += Logs_CollectionChanged;
            }
            else
            {
                System.Diagnostics.Debug.WriteLine("❌ 无法获取 App 实例");
            }

            // 页面卸载时清理
            Unloaded += DataCollectionPage_Unloaded;

            System.Diagnostics.Debug.WriteLine("✅ DataCollectionPage 初始化完成");
        }

        /// <summary>
        /// 页面卸载时清理资源
        /// </summary>
        private void DataCollectionPage_Unloaded(object sender, System.Windows.RoutedEventArgs e)
        {
            if (_viewModel != null)
            {
                _viewModel.Logs.CollectionChanged -= Logs_CollectionChanged;
                // 注意：不要在这里调用 Cleanup()，因为页面可能会被缓存和重用
            }
            System.Diagnostics.Debug.WriteLine("📤 DataCollectionPage 已卸载");
        }

        /// <summary>
        /// 日志集合变化时自动滚动到底部
        /// </summary>
        private void Logs_CollectionChanged(object sender, NotifyCollectionChangedEventArgs e)
        {
            if (e.Action == NotifyCollectionChangedAction.Add && LogListBox.Items.Count > 0)
            {
                LogListBox.ScrollIntoView(LogListBox.Items[LogListBox.Items.Count - 1]);
            }
        }
    }
}