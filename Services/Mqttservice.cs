using System;
using System.Threading;
using System.Threading.Tasks;
using MQTTnet;
using MQTTnet.Client;
using MQTTnet.Protocol;

namespace OpcPlcConnector.Services
{
    /// <summary>
    /// MQTT 服务实现
    /// 支持自动重连机制，参考 OpcUaCommunicator 的 Timer 重连逻辑
    /// </summary>
    public class MqttService : IMqttService
    {
        #region 私有字段

        private IMqttClient _mqttClient;
        private MqttFactory _factory;
        private MqttClientOptions _clientOptions;

        // 连接参数
        private string _brokerIp;
        private int _port;
        private string _clientId;
        private string _username;
        private string _password;

        // 状态管理
        private bool _isConnected;
        private bool _disposed;
        private readonly object _lockObject = new object();

        // 重连机制（参考 OpcUaCommunicator）
        private Timer _reconnectTimer;
        private bool _autoReconnect = true;
        private int _reconnectInterval = 5000; // 5秒
        private int _reconnectAttempts = 0;
        private const int MaxReconnectAttempts = 10;

        // 取消令牌
        private CancellationTokenSource _reconnectCts;

        #endregion

        #region 公共属性

        /// <summary>
        /// 是否已连接
        /// </summary>
        public bool IsConnected
        {
            get
            {
                lock (_lockObject)
                {
                    return _isConnected && _mqttClient != null && _mqttClient.IsConnected;
                }
            }
        }

        /// <summary>
        /// 是否启用自动重连（默认: true）
        /// </summary>
        public bool AutoReconnect
        {
            get => _autoReconnect;
            set => _autoReconnect = value;
        }

        /// <summary>
        /// 重连间隔（毫秒，默认: 5000，最小: 1000）
        /// </summary>
        public int ReconnectInterval
        {
            get => _reconnectInterval;
            set => _reconnectInterval = Math.Max(1000, value);
        }

        /// <summary>
        /// 当前重连尝试次数
        /// </summary>
        public int ReconnectAttempts => _reconnectAttempts;

        #endregion

        #region 事件

        /// <summary>
        /// 日志消息事件
        /// </summary>
        public event EventHandler<string> LogMessage;

        /// <summary>
        /// 连接状态变化事件
        /// </summary>
        public event EventHandler<bool> ConnectionStateChanged;

        /// <summary>
        /// 重连尝试事件
        /// </summary>
        public event EventHandler<MqttReconnectEventArgs> ReconnectAttempt;

        #endregion

        #region 构造函数

        public MqttService()
        {
            _factory = new MqttFactory();
            _mqttClient = _factory.CreateMqttClient();

            // 订阅 MQTT 客户端事件
            _mqttClient.DisconnectedAsync += OnMqttDisconnectedAsync;
        }

        #endregion

        #region 连接管理

        /// <summary>
        /// 连接到 MQTT Broker
        /// </summary>
        public async Task ConnectAsync(
            string brokerIp,
            int port,
            string clientId,
            string username = null,
            string password = null,
            CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(brokerIp))
                throw new ArgumentException("Broker IP 不能为空", nameof(brokerIp));

            if (port <= 0 || port > 65535)
                throw new ArgumentException("端口号必须在 1-65535 之间", nameof(port));

            if (string.IsNullOrWhiteSpace(clientId))
                throw new ArgumentException("客户端 ID 不能为空", nameof(clientId));

            lock (_lockObject)
            {
                if (_isConnected)
                {
                    Log("已经连接，先断开现有连接");
                    DisconnectAsync().Wait();
                }
            }

            try
            {
                // 保存连接参数
                _brokerIp = brokerIp;
                _port = port;
                _clientId = clientId;
                _username = username;
                _password = password;

                Log($"正在连接到 MQTT Broker: {_brokerIp}:{_port}");

                // 构建连接选项
                var optionsBuilder = new MqttClientOptionsBuilder()
                    .WithTcpServer(_brokerIp, _port)
                    .WithClientId(_clientId)
                    .WithCleanSession();

                // 添加认证信息
                if (!string.IsNullOrEmpty(_username))
                {
                    optionsBuilder.WithCredentials(_username, _password);
                    Log($"认证模式: 用户名/密码 ({_username})");
                }
                else
                {
                    Log("认证模式: 匿名");
                }

                _clientOptions = optionsBuilder.Build();

                // 取消旧的重连令牌
                _reconnectCts?.Cancel();
                _reconnectCts = new CancellationTokenSource();

                // 连接到 Broker
                var response = await _mqttClient.ConnectAsync(_clientOptions, cancellationToken);

                if (response.ResultCode == MqttClientConnectResultCode.Success)
                {
                    lock (_lockObject)
                    {
                        _isConnected = true;
                        _reconnectAttempts = 0;
                    }

                    Log("✅ MQTT 连接成功！");
                    OnConnectionStateChanged(true);
                }
                else
                {
                    throw new InvalidOperationException($"连接失败: {response.ResultCode} - {response.ReasonString}");
                }
            }
            catch (Exception ex)
            {
                lock (_lockObject)
                {
                    _isConnected = false;
                }

                string errorMsg = $"连接失败: {ex.Message}";
                Log($"❌ {errorMsg}");
                OnConnectionStateChanged(false);

                throw new InvalidOperationException(errorMsg, ex);
            }
        }

        /// <summary>
        /// 断开连接
        /// </summary>
        public async Task DisconnectAsync()
        {
            try
            {
                // 停止重连
                _reconnectCts?.Cancel();
                StopReconnectTimer();

                lock (_lockObject)
                {
                    _isConnected = false;
                }

                if (_mqttClient != null && _mqttClient.IsConnected)
                {
                    await _mqttClient.DisconnectAsync();
                    Log("✅ MQTT 已断开连接");
                }

                OnConnectionStateChanged(false);
            }
            catch (Exception ex)
            {
                Log($"⚠️ 断开连接时出错: {ex.Message}");
            }
        }

        #endregion

        #region 发布方法

        /// <summary>
        /// 发布消息
        /// </summary>
        public async Task PublishAsync(
            string topic,
            string payload,
            bool retain = false,
            CancellationToken cancellationToken = default)
        {
            if (!IsConnected)
                throw new InvalidOperationException("未连接到 MQTT Broker");

            if (string.IsNullOrWhiteSpace(topic))
                throw new ArgumentException("主题不能为空", nameof(topic));

            if (string.IsNullOrWhiteSpace(payload))
                throw new ArgumentException("负载不能为空", nameof(payload));

            try
            {
                var message = new MqttApplicationMessageBuilder()
                    .WithTopic(topic)
                    .WithPayload(payload)
                    .WithQualityOfServiceLevel(MqttQualityOfServiceLevel.AtLeastOnce)
                    .WithRetainFlag(retain)
                    .Build();

                await _mqttClient.PublishAsync(message, cancellationToken);

                // 记录日志（不显示完整 payload，避免日志过长）
                string payloadPreview = payload.Length > 100 ? payload.Substring(0, 100) + "..." : payload;
                Log($"✅ 发布成功: {topic} | {payloadPreview}");
            }
            catch (Exception ex)
            {
                Log($"❌ 发布失败: {topic} - {ex.Message}");
                throw new InvalidOperationException($"发布失败: {ex.Message}", ex);
            }
        }

        #endregion

        #region 重连机制（参考 OpcUaCommunicator）

        /// <summary>
        /// MQTT 断开连接事件处理
        /// </summary>
        private Task OnMqttDisconnectedAsync(MqttClientDisconnectedEventArgs e)
        {
            lock (_lockObject)
            {
                _isConnected = false;
            }

            Log($"⚠️ MQTT 连接已断开: {e.Reason}");
            OnConnectionStateChanged(false);

            // 触发自动重连
            TriggerReconnect();

            return Task.CompletedTask;
        }

        /// <summary>
        /// 触发重连
        /// </summary>
        private void TriggerReconnect()
        {
            if (!_autoReconnect) return;

            lock (_lockObject)
            {
                // 如果已经在重连中，不重复触发
                if (_reconnectTimer != null) return;

                Log($"将在 {_reconnectInterval}ms 后尝试重连...");

                _reconnectTimer = new Timer(
                    ReconnectTimerCallback,
                    null,
                    _reconnectInterval,
                    Timeout.Infinite);
            }
        }

        /// <summary>
        /// 重连定时器回调
        /// </summary>
        private async void ReconnectTimerCallback(object state)
        {
            try
            {
                _reconnectAttempts++;

                Log($"尝试重连 ({_reconnectAttempts}/{MaxReconnectAttempts})...");

                OnReconnectAttempt(_reconnectAttempts, MaxReconnectAttempts);

                // 尝试重新连接
                await ConnectAsync(_brokerIp, _port, _clientId, _username, _password, _reconnectCts.Token);

                // 重连成功
                Log($"✅ 重连成功！");
                StopReconnectTimer();
            }
            catch (Exception ex)
            {
                Log($"❌ 重连失败: {ex.Message}");

                if (_reconnectAttempts >= MaxReconnectAttempts)
                {
                    Log($"❌ 已达到最大重连次数 ({MaxReconnectAttempts})，停止重连");
                    StopReconnectTimer();
                }
                else
                {
                    // 继续尝试重连
                    lock (_lockObject)
                    {
                        if (_reconnectTimer != null)
                        {
                            _reconnectTimer.Change(_reconnectInterval, Timeout.Infinite);
                        }
                    }
                }
            }
        }

        /// <summary>
        /// 停止重连定时器
        /// </summary>
        private void StopReconnectTimer()
        {
            lock (_lockObject)
            {
                if (_reconnectTimer != null)
                {
                    _reconnectTimer.Dispose();
                    _reconnectTimer = null;
                }
            }
        }

        #endregion

        #region 事件触发方法

        /// <summary>
        /// 触发日志消息事件
        /// </summary>
        private void Log(string message)
        {
            LogMessage?.Invoke(this, $"[MQTT] {message}");
        }

        /// <summary>
        /// 触发连接状态变化事件
        /// </summary>
        private void OnConnectionStateChanged(bool isConnected)
        {
            ConnectionStateChanged?.Invoke(this, isConnected);
        }

        /// <summary>
        /// 触发重连尝试事件
        /// </summary>
        private void OnReconnectAttempt(int currentAttempt, int maxAttempts)
        {
            ReconnectAttempt?.Invoke(this, new MqttReconnectEventArgs
            {
                CurrentAttempt = currentAttempt,
                MaxAttempts = maxAttempts
            });
        }

        #endregion

        #region IDisposable

        public void Dispose()
        {
            Dispose(true);
            GC.SuppressFinalize(this);
        }

        protected virtual void Dispose(bool disposing)
        {
            if (_disposed) return;

            if (disposing)
            {
                try
                {
                    // 停止重连
                    _reconnectCts?.Cancel();
                    StopReconnectTimer();

                    // 断开连接
                    DisconnectAsync().Wait();

                    // 释放资源
                    _mqttClient?.Dispose();
                    _reconnectCts?.Dispose();
                }
                catch (Exception ex)
                {
                    Log($"⚠️ 释放资源时出错: {ex.Message}");
                }
            }

            _disposed = true;
        }

        #endregion
    }
}