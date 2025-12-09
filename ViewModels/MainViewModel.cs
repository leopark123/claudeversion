using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpcPlcConnector.Models;
using OpcPlcConnector.Services;
using System;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace OpcPlcConnector.ViewModels
{
    /// <summary>
    /// 主窗口视图模型 - 完整版（使用事件）
    /// 职责：导航管理、用户信息显示、系统状态显示
    /// </summary>
    public partial class MainViewModel : ObservableObject
    {
        #region 私有字段

        private readonly IDialogService _dialogService;
        private readonly IAuthenticationService _authService;
        private readonly PlcCommunicationManager _plcManager;
        private readonly DataCollectionService _collectionService;
        private readonly NavigationService _navigationService;
        private DispatcherTimer _statusTimer;
        private PerformanceCounter _cpuCounter;

        #endregion

        #region 构造函数

        public MainViewModel(
            PlcCommunicationManager plcManager,
            DatabaseManager dbManager,
            DataCollectionService collectionService,
            IDialogService dialogService,
            IAuthenticationService authService,
             NavigationService navigationService,
            IMqttService mqttService)
        {
            _plcManager = plcManager ?? throw new ArgumentNullException(nameof(plcManager));
            _collectionService = collectionService ?? throw new ArgumentNullException(nameof(collectionService));
            _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));
            _authService = authService ?? throw new ArgumentNullException(nameof(authService));
            _navigationService = navigationService ?? throw new ArgumentNullException(nameof(navigationService));

            // 订阅导航事件（使用传入的实例，不要重新创建）
            _navigationService.Navigated += OnNavigated;

            System.Diagnostics.Debug.WriteLine("🏗️ MainViewModel 构造函数开始");

            try
            {
                // 构建导航菜单
                NavigationItems = NavigationMenuBuilder.BuildNavigationMenu();

                // 更新用户信息
                UpdateCurrentUserInfo();

                // 订阅认证事件
                _authService.AuthenticationChanged += OnAuthenticationChanged;

                // 订阅PLC和采集服务事件（✅ 使用事件版本）
                _plcManager.ConnectionStateChanged += OnConnectionStateChanged;
                _collectionService.CollectionStateChanged += OnCollectionStateChanged;

                // 初始化连接状态
                UpdateConnectionStatus();

                // 初始化系统状态监控
                InitializeSystemMonitoring();


                System.Diagnostics.Debug.WriteLine("✅ MainViewModel 初始化完成");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ MainViewModel 构造函数异常: {ex.Message}");
                throw;
            }
        }

        #endregion

        #region 属性

        /// <summary>
        /// 导航菜单项
        /// </summary>
        [ObservableProperty]
        private ObservableCollection<NavigationItem> _navigationItems;

        /// <summary>
        /// 当前用户信息
        /// </summary>
        [ObservableProperty]
        private string _currentUserInfo = "未登录";

        /// <summary>
        /// 当前页面路径（面包屑）
        /// </summary>
        [ObservableProperty]
        private string _currentPagePath = "首页";

        /// <summary>
        /// Frame是否为空（显示欢迎提示）
        /// </summary>
        [ObservableProperty]
        private bool _isFrameEmpty = true;

        /// <summary>
        /// 连接状态
        /// </summary>
        [ObservableProperty]
        private bool _isConnected;

        /// <summary>
        /// 连接状态文本
        /// </summary>
        [ObservableProperty]
        private string _connectionStatus = "未连接";

        /// <summary>
        /// 是否正在采集
        /// </summary>
        [ObservableProperty]
        private bool _isCollecting;

        /// <summary>
        /// 系统状态
        /// </summary>
        [ObservableProperty]
        private string _systemStatus = "待机";

        /// <summary>
        /// 数据点数量
        /// </summary>
        [ObservableProperty]
        private int _dataPointCount = 0;

        /// <summary>
        /// CPU使用率
        /// </summary>
        [ObservableProperty]
        private double _cpuUsage = 0;

        /// <summary>
        /// 内存使用量（MB）
        /// </summary>
        [ObservableProperty]
        private double _memoryUsage = 0;

        /// <summary>
        /// 是否为管理员
        /// </summary>
        public bool IsAdministrator =>
            _authService.IsAuthenticated &&
            _authService.CurrentUser?.Role == UserRole.Administrator;

        #endregion

        #region 导航相关

        /// <summary>
        /// 初始化导航服务
        /// </summary>
        public void InitializeNavigation(Frame mainFrame)
        {
            _navigationService.Initialize(mainFrame);
            System.Diagnostics.Debug.WriteLine("✅ 导航服务已初始化");
        }

        /// <summary>
        /// 导航命令
        /// </summary>
        [RelayCommand]
        private void Navigate(NavigationItem item)
        {
            System.Diagnostics.Debug.WriteLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
            System.Diagnostics.Debug.WriteLine($"🔔 Navigate方法被调用");
            System.Diagnostics.Debug.WriteLine($"📌 item: {item?.DisplayName ?? "null"}");
            System.Diagnostics.Debug.WriteLine($"📌 PageName: {item?.PageName ?? "null"}");

            if (item == null) return;

            try
            {
                if (item.IsGroup)
                {
                    System.Diagnostics.Debug.WriteLine($"📂 切换展开状态");
                    item.IsExpanded = !item.IsExpanded;
                    return;
                }

                if (!string.IsNullOrEmpty(item.PageName))
                {
                    System.Diagnostics.Debug.WriteLine($"🚀 开始导航到: {item.PageName}");

                    ClearAllSelections(NavigationItems);
                    item.IsSelected = true;

                    // ⭐ 关键：执行导航
                    _navigationService.NavigateTo(item.PageName);

                    IsFrameEmpty = false;
                    System.Diagnostics.Debug.WriteLine($"✅ 导航完成");
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 导航异常: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"❌ 堆栈: {ex.StackTrace}");
                _dialogService.ShowMessage($"导航失败: {ex.Message}", "错误");
            }

            System.Diagnostics.Debug.WriteLine("━━━━━━━━━━━━━━━━━━━━━━━━━━━━━━");
        }

        /// <summary>
        /// 导航完成事件处理
        /// </summary>
        private void OnNavigated(object sender, string pageName)
        {
            // 更新面包屑
            var selectedItem = FindSelectedItem(NavigationItems);
            if (selectedItem != null)
            {
                var path = GetNavigationPath(selectedItem);
                CurrentPagePath = path;
            }

            System.Diagnostics.Debug.WriteLine($"✅ 导航完成: {pageName}");
        }

        /// <summary>
        /// 清除所有选中状态
        /// </summary>
        private void ClearAllSelections(ObservableCollection<NavigationItem> items)
        {
            if (items == null) return;

            foreach (var item in items)
            {
                item.IsSelected = false;
                if (item.Children != null && item.Children.Count > 0)
                {
                    ClearAllSelections(item.Children);
                }
            }
        }

        /// <summary>
        /// 查找选中的项
        /// </summary>
        private NavigationItem FindSelectedItem(ObservableCollection<NavigationItem> items)
        {
            if (items == null) return null;

            foreach (var item in items)
            {
                if (item.IsSelected) return item;

                if (item.Children != null && item.Children.Count > 0)
                {
                    var found = FindSelectedItem(item.Children);
                    if (found != null) return found;
                }
            }

            return null;
        }

        /// <summary>
        /// 获取导航路径（面包屑）
        /// </summary>
        private string GetNavigationPath(NavigationItem item)
        {
            if (item == null) return "首页";

            var path = item.DisplayName;
            var parent = item.Parent;

            while (parent != null)
            {
                path = $"{parent.DisplayName} > {path}";
                parent = parent.Parent;
            }

            return path;
        }

        #endregion

        #region 用户相关命令

        /// <summary>
        /// 修改密码命令
        /// </summary>
        [RelayCommand]
        private void ChangePassword()
        {
            _dialogService.ShowMessage("修改密码功能开发中...", "提示");
        }

        /// <summary>
        /// 我的设置命令
        /// </summary>
        [RelayCommand]
        private void MySettings()
        {
            _dialogService.ShowMessage("个人设置功能开发中...", "提示");
        }

        /// <summary>
        /// 退出登录命令
        /// </summary>
        [RelayCommand]
        private void Logout()
        {
            var result = MessageBox.Show(
                "确定要退出登录吗？",
                "确认",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                _authService.Logout();
                Application.Current.Shutdown();
            }
        }

        #endregion

        #region 事件处理

        /// <summary>
        /// 认证状态变化处理
        /// </summary>
        private void OnAuthenticationChanged(object sender, EventArgs e)
        {
            UpdateCurrentUserInfo();
        }

        /// <summary>
        /// 更新当前用户信息
        /// </summary>
        private void UpdateCurrentUserInfo()
        {
            if (_authService.IsAuthenticated && _authService.CurrentUser != null)
            {
                var user = _authService.CurrentUser;
                CurrentUserInfo = $"{user.Username} ({user.Role})";
            }
            else
            {
                CurrentUserInfo = "未登录";
            }
        }

        /// <summary>
        /// 连接状态变化处理（✅ 事件版本）
        /// </summary>
        private void OnConnectionStateChanged(object sender, bool isConnected)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                IsConnected = isConnected;
                ConnectionStatus = isConnected ? "已连接" : "未连接";
                System.Diagnostics.Debug.WriteLine($"🔌 连接状态变化: {ConnectionStatus}");
            });
        }

        /// <summary>
        /// 采集状态变化处理（✅ 事件版本）
        /// </summary>
        private void OnCollectionStateChanged(object sender, bool isCollecting)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                IsCollecting = isCollecting;
                SystemStatus = isCollecting ? "采集中" : "待机";
                System.Diagnostics.Debug.WriteLine($"📊 采集状态变化: {SystemStatus}");
            });
        }

        /// <summary>
        /// 更新连接状态（用于初始化）
        /// </summary>
        private void UpdateConnectionStatus()
        {
            Application.Current?.Dispatcher.Invoke(() =>
            {
                IsConnected = _plcManager.IsConnected;
                ConnectionStatus = IsConnected ? "已连接" : "未连接";

                IsCollecting = _collectionService.IsRunning;
                SystemStatus = IsCollecting ? "采集中" : "待机";
            });
        }

        #endregion

        #region 系统监控

        /// <summary>
        /// 初始化系统监控
        /// </summary>
        private void InitializeSystemMonitoring()
        {
            try
            {
                // 初始化CPU性能计数器
                _cpuCounter = new PerformanceCounter("Processor", "% Processor Time", "_Total");

                // 先调用一次获取初始值
                _cpuCounter.NextValue();

                // 创建定时器（每1秒更新一次）
                _statusTimer = new DispatcherTimer
                {
                    Interval = TimeSpan.FromSeconds(1)
                };
                _statusTimer.Tick += StatusTimer_Tick;
                _statusTimer.Start();

                System.Diagnostics.Debug.WriteLine("✅ 系统监控已启动");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 系统监控初始化失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 状态定时器Tick事件
        /// </summary>
        private void StatusTimer_Tick(object sender, EventArgs e)
        {
            try
            {
                // 更新CPU使用率
                if (_cpuCounter != null)
                {
                    CpuUsage = _cpuCounter.NextValue();
                }

                // 更新内存使用量
                var process = Process.GetCurrentProcess();
                MemoryUsage = process.WorkingSet64 / (1024.0 * 1024.0);
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ 状态更新失败: {ex.Message}");
            }
        }

        #endregion

        #region 清理资源

        /// <summary>
        /// 清理资源
        /// </summary>
        public void Cleanup()
        {
            try
            {
                System.Diagnostics.Debug.WriteLine("🧹 MainViewModel 开始清理资源");

                // 停止定时器
                if (_statusTimer != null)
                {
                    _statusTimer.Stop();
                    _statusTimer.Tick -= StatusTimer_Tick;
                    _statusTimer = null;
                }

                // 释放性能计数器
                _cpuCounter?.Dispose();

                // 取消事件订阅
                if (_navigationService != null)
                {
                    _navigationService.Navigated -= OnNavigated;
                }

                if (_authService != null)
                {
                    _authService.AuthenticationChanged -= OnAuthenticationChanged;
                }

                if (_plcManager != null)
                {
                    _plcManager.ConnectionStateChanged -= OnConnectionStateChanged;
                }

                if (_collectionService != null)
                {
                    _collectionService.CollectionStateChanged -= OnCollectionStateChanged;
                }

                System.Diagnostics.Debug.WriteLine("✅ MainViewModel 资源清理完成");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"⚠️ MainViewModel 清理资源时出错: {ex.Message}");
            }
        }

        #endregion
    }
}