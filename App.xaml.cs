using System;
using System.Windows;
using OpcPlcConnector.Services;
using OpcPlcConnector.ViewModels;
using OpcPlcConnector.Views;

namespace OpcPlcConnector
{
    /// <summary>
    /// App.xaml 的交互逻辑 - 完整版（包含 NavigationService）
    /// </summary>
    public partial class App : Application
    {
        #region 公共服务属性

        public DatabaseManager DbManager { get; private set; }
        public PlcCommunicationManager PlcManager { get; private set; }
        public DataCollectionService CollectionService { get; private set; }
        public IDialogService DialogService { get; private set; }
        public IAuthenticationService AuthService { get; private set; }
        public IMqttService MqttService { get; private set; }
        public NavigationService NavigationService { get; private set; }  // ← 新增
        public MainViewModel MainViewModel { get; private set; }  // ← 新增

        #endregion

        #region 应用程序启动

        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);

            // ✅ 关键修复：设置 ShutdownMode 为 OnExplicitShutdown
            this.ShutdownMode = ShutdownMode.OnExplicitShutdown;

            System.Diagnostics.Debug.WriteLine("========================================");
            System.Diagnostics.Debug.WriteLine("🚀 应用程序启动");
            System.Diagnostics.Debug.WriteLine($"📋 ShutdownMode: {this.ShutdownMode}");
            System.Diagnostics.Debug.WriteLine("========================================");

            try
            {
                // 1. 初始化核心服务
                System.Diagnostics.Debug.WriteLine("📋 步骤 1: 初始化服务...");
                InitializeServices();
                System.Diagnostics.Debug.WriteLine("✅ 步骤 1 完成: 服务初始化成功");

                // 2. 尝试自动登录
                System.Diagnostics.Debug.WriteLine("📋 步骤 2: 尝试自动登录...");
                bool autoLoginSuccess = AuthService.TryAutoLogin();
                System.Diagnostics.Debug.WriteLine($"🔍 自动登录结果: {autoLoginSuccess}");

                if (!autoLoginSuccess)
                {
                    // 3. 显示登录窗口
                    System.Diagnostics.Debug.WriteLine("📋 步骤 3: 显示登录窗口...");
                    var loginWindow = new LoginWindow();
                    var loginViewModel = new LoginViewModel(AuthService, DialogService);
                    loginWindow.DataContext = loginViewModel;

                    System.Diagnostics.Debug.WriteLine("📋 调用 ShowDialog()...");
                    bool? dialogResult = loginWindow.ShowDialog();
                    System.Diagnostics.Debug.WriteLine($"📋 ShowDialog() 返回值: {dialogResult}");

                    // 如果登录失败，退出应用
                    if (dialogResult != true)
                    {
                        System.Diagnostics.Debug.WriteLine("❌ 登录失败或取消，准备退出应用");
                        System.Diagnostics.Debug.WriteLine("========================================");
                        Shutdown();
                        return;
                    }

                    System.Diagnostics.Debug.WriteLine("✅ 步骤 3 完成: 登录成功");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("✅ 步骤 2 完成: 自动登录成功");
                }

                // 4. 登录成功，创建并显示主窗口
                System.Diagnostics.Debug.WriteLine("📋 步骤 4: 创建主窗口...");
                CreateMainWindow();
                System.Diagnostics.Debug.WriteLine("✅ 步骤 4 完成: 主窗口创建成功");

                // ✅ 关键修复：主窗口创建后，改回 OnMainWindowClose 模式
                System.Diagnostics.Debug.WriteLine("📋 步骤 5: 切换 ShutdownMode...");
                this.ShutdownMode = ShutdownMode.OnMainWindowClose;
                System.Diagnostics.Debug.WriteLine($"✅ ShutdownMode 已切换为: {this.ShutdownMode}");

                System.Diagnostics.Debug.WriteLine("========================================");
                System.Diagnostics.Debug.WriteLine("🎉 应用程序启动完成");
                System.Diagnostics.Debug.WriteLine("========================================");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("========================================");
                System.Diagnostics.Debug.WriteLine($"❌❌❌ 启动异常 ❌❌❌");
                System.Diagnostics.Debug.WriteLine($"异常类型: {ex.GetType().Name}");
                System.Diagnostics.Debug.WriteLine($"异常消息: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"堆栈跟踪:\n{ex.StackTrace}");
                System.Diagnostics.Debug.WriteLine("========================================");

                MessageBox.Show(
                    $"应用程序启动失败:\n\n{ex.Message}\n\n{ex.StackTrace}",
                    "启动错误",
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);

                Shutdown();
            }
        }

        #endregion

        #region 服务初始化

        private void InitializeServices()
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("  → 初始化数据库...");
                DbManager = new DatabaseManager("PlcData.db");
                DbManager.LogMessage += (s, msg) => System.Diagnostics.Debug.WriteLine($"[DB] {msg}");
                System.Diagnostics.Debug.WriteLine("  ✓ 数据库初始化成功");

                System.Diagnostics.Debug.WriteLine("  → 初始化PLC通讯管理器...");
                PlcManager = new PlcCommunicationManager();
                PlcManager.LogMessage += (s, msg) => System.Diagnostics.Debug.WriteLine($"[PLC] {msg}");
                System.Diagnostics.Debug.WriteLine("  ✓ PLC通讯管理器初始化成功");

                System.Diagnostics.Debug.WriteLine("  → 初始化数据采集服务...");
                CollectionService = new DataCollectionService(PlcManager, DbManager);
                CollectionService.LogMessage += (s, msg) => System.Diagnostics.Debug.WriteLine($"[Collection] {msg}");
                System.Diagnostics.Debug.WriteLine("  ✓ 数据采集服务初始化成功");

                System.Diagnostics.Debug.WriteLine("  → 初始化对话框服务...");
                DialogService = new DialogService();
                System.Diagnostics.Debug.WriteLine("  ✓ 对话框服务初始化成功");

                System.Diagnostics.Debug.WriteLine("  → 初始化认证服务...");
                AuthService = new AuthenticationService(DbManager);
                AuthService.LogMessage += (s, msg) => System.Diagnostics.Debug.WriteLine($"[Auth] {msg}");
                System.Diagnostics.Debug.WriteLine("  ✓ 认证服务初始化成功");

                System.Diagnostics.Debug.WriteLine("  → 初始化 MQTT 服务...");
                MqttService = new MqttService();
                MqttService.LogMessage += (s, msg) => System.Diagnostics.Debug.WriteLine($"[MQTT] {msg}");
                System.Diagnostics.Debug.WriteLine("  ✓ MQTT 服务初始化成功");

                // ✅ 新增：初始化 NavigationService
                System.Diagnostics.Debug.WriteLine("  → 初始化导航服务...");
                NavigationService = new NavigationService();
                System.Diagnostics.Debug.WriteLine("  ✓ 导航服务初始化成功");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"  ❌ 服务初始化失败: {ex.Message}");
                throw new Exception($"服务初始化失败: {ex.Message}", ex);
            }
        }

        #endregion

        #region 主窗口创建

        private void CreateMainWindow()
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("  → 创建 MainWindow 实例...");
                var mainWindow = new MainWindow();
                System.Diagnostics.Debug.WriteLine("  ✓ MainWindow 实例创建成功");

                System.Diagnostics.Debug.WriteLine("  → 创建 MainViewModel 实例...");

                // ✅ 创建 MainViewModel（传入所有必需的服务）
                MainViewModel = new MainViewModel(
                    PlcManager,
                    DbManager,
                    CollectionService,
                    DialogService,
                    AuthService,
                    NavigationService,  // ← 新增
                    MqttService);

                System.Diagnostics.Debug.WriteLine("  ✓ MainViewModel 实例创建成功");

                System.Diagnostics.Debug.WriteLine("  → 设置 DataContext...");
                mainWindow.DataContext = MainViewModel;
                System.Diagnostics.Debug.WriteLine("  ✓ DataContext 设置成功");

                // ✅ 初始化导航服务（传入 Frame）
                System.Diagnostics.Debug.WriteLine("  → 初始化导航...");
                // 注意：MainWindow 中需要有名为 MainFrame 的 Frame 控件
                var mainFrame = mainWindow.FindName("MainFrame") as System.Windows.Controls.Frame;
                if (mainFrame != null)
                {
                    MainViewModel.InitializeNavigation(mainFrame);
                    System.Diagnostics.Debug.WriteLine("  ✓ 导航初始化成功");
                }
                else
                {
                    System.Diagnostics.Debug.WriteLine("  ⚠️ 未找到 MainFrame");
                }

                // ✅ 先设置为主窗口
                System.Diagnostics.Debug.WriteLine("  → 设置为应用程序主窗口...");
                this.MainWindow = mainWindow;
                System.Diagnostics.Debug.WriteLine($"  ✓ MainWindow 属性设置成功");

                // ✅ 显示窗口
                System.Diagnostics.Debug.WriteLine("  → 显示窗口...");
                mainWindow.Show();
                System.Diagnostics.Debug.WriteLine("  ✓ Show() 调用完成");

                // ✅ 激活窗口
                System.Diagnostics.Debug.WriteLine("  → 激活窗口...");
                mainWindow.Activate();
                System.Diagnostics.Debug.WriteLine("  ✓ 窗口已激活");

                // 检查窗口状态
                System.Diagnostics.Debug.WriteLine($"  ✓ 窗口可见性: {mainWindow.IsVisible}");
                System.Diagnostics.Debug.WriteLine($"  ✓ 窗口已加载: {mainWindow.IsLoaded}");
                System.Diagnostics.Debug.WriteLine($"  ✓ 窗口是否激活: {mainWindow.IsActive}");
                System.Diagnostics.Debug.WriteLine($"  ✅ 主窗口已创建 - 当前用户: {AuthService.CurrentUser?.Username}");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"  ❌❌❌ 创建主窗口异常 ❌❌❌");
                System.Diagnostics.Debug.WriteLine($"  异常类型: {ex.GetType().Name}");
                System.Diagnostics.Debug.WriteLine($"  异常消息: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"  堆栈跟踪:\n{ex.StackTrace}");

                if (ex.InnerException != null)
                {
                    System.Diagnostics.Debug.WriteLine($"  内部异常: {ex.InnerException.Message}");
                    System.Diagnostics.Debug.WriteLine($"  内部异常堆栈:\n{ex.InnerException.StackTrace}");
                }

                throw new Exception($"创建主窗口失败: {ex.Message}", ex);
            }
        }

        #endregion

        #region 应用程序退出

        protected override void OnExit(ExitEventArgs e)
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("========================================");
                System.Diagnostics.Debug.WriteLine("🛑 应用程序退出");
                System.Diagnostics.Debug.WriteLine("========================================");

                // ✅ 清理 MainViewModel
                System.Diagnostics.Debug.WriteLine("  → 清理 MainViewModel...");
                MainViewModel?.Cleanup();
                System.Diagnostics.Debug.WriteLine("  ✓ MainViewModel 已清理");

                System.Diagnostics.Debug.WriteLine("  → 停止数据采集服务...");
                CollectionService?.Stop();
                CollectionService?.Dispose();
                System.Diagnostics.Debug.WriteLine("  ✓ 数据采集服务已停止");

                System.Diagnostics.Debug.WriteLine("  → 断开 MQTT 连接...");
                if (MqttService?.IsConnected == true)
                {
                    MqttService.DisconnectAsync().Wait();
                }
                MqttService?.Dispose();
                System.Diagnostics.Debug.WriteLine("  ✓ MQTT 连接已断开");

                System.Diagnostics.Debug.WriteLine("  → 断开PLC连接...");
                if (PlcManager?.IsConnected == true)
                {
                    PlcManager.Disconnect();
                }
                PlcManager?.Dispose();
                System.Diagnostics.Debug.WriteLine("  ✓ PLC连接已断开");

                System.Diagnostics.Debug.WriteLine("  → 关闭数据库连接...");
                DbManager?.Dispose();
                System.Diagnostics.Debug.WriteLine("  ✓ 数据库连接已关闭");

                System.Diagnostics.Debug.WriteLine("✅ 应用程序已安全退出");
                System.Diagnostics.Debug.WriteLine("========================================");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 退出时发生错误: {ex.Message}");
            }
            finally
            {
                base.OnExit(e);
            }
        }

        #endregion

        #region 全局异常处理

        private void Application_DispatcherUnhandledException(
            object sender,
            System.Windows.Threading.DispatcherUnhandledExceptionEventArgs e)
        {
            System.Diagnostics.Debug.WriteLine("========================================");
            System.Diagnostics.Debug.WriteLine("❌❌❌ 未处理的异常 ❌❌❌");
            System.Diagnostics.Debug.WriteLine($"异常类型: {e.Exception.GetType().Name}");
            System.Diagnostics.Debug.WriteLine($"异常消息: {e.Exception.Message}");
            System.Diagnostics.Debug.WriteLine($"堆栈跟踪:\n{e.Exception.StackTrace}");
            System.Diagnostics.Debug.WriteLine("========================================");

            string errorMessage = $"发生未处理的异常:\n\n{e.Exception.Message}";

            MessageBox.Show(
                errorMessage,
                "错误",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            // 记录到日志
            if (AuthService != null)
            {
                try
                {
                    AuthService.LogOperation(
                        "系统错误",
                        errorMessage,
                        false,
                        e.Exception.StackTrace);
                }
                catch { }
            }

            // 标记为已处理，防止应用崩溃
            e.Handled = true;
        }

        #endregion
    }
}