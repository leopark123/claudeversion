using System.Windows;
using OpcPlcConnector.Services;
using OpcPlcConnector.ViewModels;
using OpcPlcConnector.Views;

namespace OpcPlcConnector
{
    public partial class App : Application
    {
        // 全局服务单例
        public DatabaseManager DbManager { get; private set; }
        public PlcCommunicationManager PlcManager { get; private set; }
        public DataCollectionService CollectionService { get; private set; }
        public DialogService DialogService { get; private set; }

        private void App_Startup(object sender, StartupEventArgs e)
        {
            // 1. 初始化服务层
            DbManager = new DatabaseManager("PlcData.db");
            PlcManager = new PlcCommunicationManager();
            CollectionService = new DataCollectionService(PlcManager, DbManager);
            DialogService = new DialogService();

            // 2. 注入依赖并创建主 VM
            var mainVm = new MainViewModel(PlcManager, DbManager, CollectionService, DialogService);

            // 3. 启动主窗口
            var mainWindow = new MainWindow
            {
                DataContext = mainVm
            };
            mainWindow.Show();
        }

        protected override void OnExit(ExitEventArgs e)
        {
            CollectionService?.Dispose();
            PlcManager?.Dispose();
            DbManager?.Dispose();
            base.OnExit(e);
        }
    }
}