using System;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpcPlcConnector.Services;

namespace OpcPlcConnector.ViewModels
{
    /// <summary>
    /// MQTT 配置视图模型
    /// 使用 CommunityToolkit.Mvvm 实现 MVVM 模式
    /// </summary>
    public partial class MqttConfigViewModel : ObservableObject
    {
        #region 依赖注入的服务

        private readonly IMqttService _mqttService;
        private readonly IDialogService _dialogService;

        #endregion

        #region 可观察属性

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(StatusText))]
        [NotifyPropertyChangedFor(nameof(StatusColor))]
        private bool _isConnected;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(ConnectCommand))]
        [NotifyCanExecuteChangedFor(nameof(TestConnectionCommand))]
        private bool _isBusy;

        [ObservableProperty]
        private string _brokerIp = "localhost";

        [ObservableProperty]
        private int _port = 1883;

        [ObservableProperty]
        private string _clientId = $"OpcPlcConnector_{Guid.NewGuid():N}";

        [ObservableProperty]
        private string _username = "";

        [ObservableProperty]
        private string _password = "";

        [ObservableProperty]
        private string _topic = "plc/data";

        [ObservableProperty]
        private bool _enableAuth;

        [ObservableProperty]
        private bool _autoReconnect = true;

        [ObservableProperty]
        private int _reconnectInterval = 5;

        [ObservableProperty]
        private string _statusMessage = "未连接";

        #endregion

        #region 计算属性

        public string StatusText => IsConnected ? "✅ 已连接" : "⭕ 未连接";
        public string StatusColor => IsConnected ? "#137333" : "#C5221F";

        #endregion

        #region 构造函数

        public MqttConfigViewModel(IMqttService mqttService, IDialogService dialogService)
        {
            _mqttService = mqttService ?? throw new ArgumentNullException(nameof(mqttService));
            _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));

            // 订阅 MQTT 服务事件
            _mqttService.LogMessage += OnMqttLogMessage;
            _mqttService.ConnectionStateChanged += OnMqttConnectionStateChanged;
            _mqttService.ReconnectAttempt += OnMqttReconnectAttempt;

            // 加载配置
            LoadSettings();
        }

        #endregion

        #region 命令

        /// <summary>
        /// 连接/断开命令
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanConnect))]
        private async Task ConnectAsync()
        {
            if (IsConnected)
            {
                // 断开连接
                await DisconnectInternalAsync();
            }
            else
            {
                // 连接
                await ConnectInternalAsync();
            }
        }

        private bool CanConnect() => !IsBusy;

        /// <summary>
        /// 保存配置命令
        /// </summary>
        [RelayCommand]
        private void SaveSettings()
        {
            try
            {
                Properties.Settings.Default.MqttBrokerIp = BrokerIp;
                Properties.Settings.Default.MqttPort = Port;
                Properties.Settings.Default.MqttClientId = ClientId;
                Properties.Settings.Default.MqttUsername = Username;
                Properties.Settings.Default.MqttPassword = Password;
                Properties.Settings.Default.MqttTopic = Topic;
                Properties.Settings.Default.MqttEnableAuth = EnableAuth;
                Properties.Settings.Default.MqttAutoReconnect = AutoReconnect;
                Properties.Settings.Default.MqttReconnectInterval = ReconnectInterval;
                Properties.Settings.Default.Save();

                _dialogService.ShowMessage("✅ 配置已保存", "保存成功");
                StatusMessage = "配置已保存";
            }
            catch (Exception ex)
            {
                _dialogService.ShowMessage($"❌ 保存失败: {ex.Message}", "错误");
                StatusMessage = $"保存失败: {ex.Message}";
            }
        }

        /// <summary>
        /// 测试连接命令
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanConnect))]
        private async Task TestConnectionAsync()
        {
            if (IsConnected)
            {
                _dialogService.ShowMessage("当前已连接，请先断开", "提示");
                return;
            }

            IsBusy = true;
            StatusMessage = "正在测试连接...";

            try
            {
                await _mqttService.ConnectAsync(
                    BrokerIp,
                    Port,
                    ClientId,
                    EnableAuth ? Username : null,
                    EnableAuth ? Password : null);

                _dialogService.ShowMessage("✅ 连接测试成功！", "测试结果");
                StatusMessage = "连接测试成功";

                // 测试完成后断开
                await _mqttService.DisconnectAsync();
            }
            catch (Exception ex)
            {
                _dialogService.ShowMessage($"❌ 连接测试失败:\n{ex.Message}", "测试结果");
                StatusMessage = $"连接测试失败: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        /// <summary>
        /// 生成新的客户端 ID 命令
        /// </summary>
        [RelayCommand]
        private void GenerateClientId()
        {
            ClientId = $"OpcPlcConnector_{Guid.NewGuid():N}";
            StatusMessage = "已生成新的客户端 ID";
        }

        #endregion

        #region 私有方法

        /// <summary>
        /// 内部连接方法
        /// </summary>
        private async Task ConnectInternalAsync()
        {
            if (string.IsNullOrWhiteSpace(BrokerIp))
            {
                _dialogService.ShowMessage("请输入 Broker IP 地址", "验证错误");
                return;
            }

            if (Port <= 0 || Port > 65535)
            {
                _dialogService.ShowMessage("端口号必须在 1-65535 之间", "验证错误");
                return;
            }

            if (string.IsNullOrWhiteSpace(ClientId))
            {
                _dialogService.ShowMessage("请输入客户端 ID", "验证错误");
                return;
            }

            if (EnableAuth && string.IsNullOrWhiteSpace(Username))
            {
                _dialogService.ShowMessage("启用认证时必须输入用户名", "验证错误");
                return;
            }

            IsBusy = true;
            StatusMessage = "正在连接...";

            try
            {
                // 应用重连配置
                _mqttService.AutoReconnect = AutoReconnect;
                _mqttService.ReconnectInterval = ReconnectInterval * 1000; // 转换为毫秒

                await _mqttService.ConnectAsync(
                    BrokerIp,
                    Port,
                    ClientId,
                    EnableAuth ? Username : null,
                    EnableAuth ? Password : null);

                StatusMessage = "连接成功";
            }
            catch (Exception ex)
            {
                _dialogService.ShowMessage($"连接失败:\n{ex.Message}", "错误");
                StatusMessage = $"连接失败: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        /// <summary>
        /// 内部断开方法
        /// </summary>
        private async Task DisconnectInternalAsync()
        {
            IsBusy = true;
            StatusMessage = "正在断开...";

            try
            {
                await _mqttService.DisconnectAsync();
                StatusMessage = "已断开";
            }
            catch (Exception ex)
            {
                _dialogService.ShowMessage($"断开失败:\n{ex.Message}", "错误");
                StatusMessage = $"断开失败: {ex.Message}";
            }
            finally
            {
                IsBusy = false;
            }
        }

        /// <summary>
        /// 加载配置
        /// </summary>
        private void LoadSettings()
        {
            try
            {
                BrokerIp = Properties.Settings.Default.MqttBrokerIp;
                Port = Properties.Settings.Default.MqttPort;
                ClientId = Properties.Settings.Default.MqttClientId;
                Username = Properties.Settings.Default.MqttUsername;
                Password = Properties.Settings.Default.MqttPassword;
                Topic = Properties.Settings.Default.MqttTopic;
                EnableAuth = Properties.Settings.Default.MqttEnableAuth;
                AutoReconnect = Properties.Settings.Default.MqttAutoReconnect;
                ReconnectInterval = Properties.Settings.Default.MqttReconnectInterval;
            }
            catch
            {
                // 使用默认值
            }
        }

        #endregion

        #region 事件处理

        /// <summary>
        /// 处理 MQTT 日志消息
        /// </summary>
        private void OnMqttLogMessage(object sender, string message)
        {
            StatusMessage = message;
        }

        /// <summary>
        /// 处理 MQTT 连接状态变化
        /// </summary>
        private void OnMqttConnectionStateChanged(object sender, bool isConnected)
        {
            IsConnected = isConnected;
            OnPropertyChanged(nameof(StatusText));
            OnPropertyChanged(nameof(StatusColor));
        }

        /// <summary>
        /// 处理 MQTT 重连尝试
        /// </summary>
        private void OnMqttReconnectAttempt(object sender, MqttReconnectEventArgs e)
        {
            StatusMessage = $"正在重连 ({e.CurrentAttempt}/{e.MaxAttempts})...";
        }

        #endregion
    }
}