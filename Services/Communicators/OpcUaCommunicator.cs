using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography.X509Certificates;
using Opc.Ua;
using Opc.Ua.Client;
using Opc.Ua.Configuration;

namespace OpcPlcConnector.Services.Communicators
{
    /// <summary>
    /// OPC UA 通讯器 - 增强版
    /// 功能特性：
    /// 1. ✅ 用户名密码认证
    /// 2. ✅ 证书安全支持
    /// 3. ✅ 自动重连机制
    /// 4. ✅ 完整的异步支持（async/await）
    /// 5. ✅ 详细的错误处理和日志
    /// 6. ✅ 与现有 IPlcCommunicator 接口完全兼容
    /// 
    /// 连接字符串格式：
    /// - 基本连接: opc.tcp://hostname:port/path
    /// - 带认证: opc.tcp://hostname:port/path|username|password
    /// - 带安全: opc.tcp://hostname:port/path|username|password|true
    /// 
    /// 使用示例：
    /// <code>
    /// var communicator = new OpcUaCommunicator();
    /// 
    /// // 监听事件
    /// communicator.LogMessage += (s, msg) => Console.WriteLine(msg);
    /// communicator.ConnectionStateChanged += (s, connected) => Console.WriteLine($"连接状态: {connected}");
    /// 
    /// // 连接（支持异步）
    /// await communicator.ConnectAsync("opc.tcp://localhost:4840/UAServer|admin|password|true");
    /// 
    /// // 批量读取（支持异步）
    /// var tags = new Dictionary&lt;string, Type&gt;
    /// {
    ///     { "ns=2;s=Temperature", typeof(float) },
    ///     { "ns=2;s=Pressure", typeof(float) }
    /// };
    /// var results = await communicator.ReadMultipleAsync(tags);
    /// 
    /// // 自动重连
    /// communicator.AutoReconnect = true;
    /// communicator.ReconnectInterval = 5000; // 5秒
    /// </code>
    /// </summary>
    public class OpcUaCommunicator : IPlcCommunicator
    {
        #region 私有字段

        private Session _session;
        private ApplicationInstance _application;
        private ApplicationConfiguration _appConfig;

        // 订阅管理
        private Dictionary<string, Subscription> _subscriptions;
        private Dictionary<string, MonitoredItem> _monitoredItems;

        // 连接参数
        private string _endpointUrl;
        private string _username;
        private string _password;
        private X509Certificate2 _clientCertificate;
        private bool _useSecurity;

        // 状态管理
        private bool _isConnected;
        private bool _disposed;
        private readonly object _lockObject = new object();

        // 重连机制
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
        public bool IsConnected => _isConnected && _session != null && _session.Connected;

        /// <summary>
        /// 是否支持浏览
        /// </summary>
        public bool CanBrowse => true;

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
        public event EventHandler<ReconnectEventArgs> ReconnectAttempt;

        #endregion

        #region 构造函数

        public OpcUaCommunicator()
        {
            _subscriptions = new Dictionary<string, Subscription>();
            _monitoredItems = new Dictionary<string, MonitoredItem>();
            _reconnectCts = new CancellationTokenSource();
        }

        #endregion

        #region 连接方法

        /// <summary>
        /// 连接到 OPC UA 服务器（同步方法 - IPlcCommunicator 接口兼容）
        /// 
        /// 连接字符串格式:
        /// - 基本: opc.tcp://hostname:port/path
        /// - 认证: opc.tcp://hostname:port/path|username|password
        /// - 安全: opc.tcp://hostname:port/path|username|password|true
        /// 
        /// 示例:
        /// - "opc.tcp://localhost:4840/UAServer"
        /// - "opc.tcp://192.168.1.100:4840/OPCUA|admin|admin123"
        /// - "opc.tcp://plc.company.com:4840/UA|user|pass|true"
        /// </summary>
        public void Connect(string connectionString)
        {
            // 同步包装异步方法以保持接口兼容
            try
            {
                ConnectAsync(connectionString).Wait();
            }
            catch (AggregateException ex)
            {
                // 展开聚合异常
                throw ex.InnerException ?? ex;
            }
        }

        /// <summary>
        /// 异步连接到 OPC UA 服务器
        /// </summary>
        /// <param name="connectionString">连接字符串</param>
        /// <param name="cancellationToken">取消令牌</param>
        public async Task ConnectAsync(string connectionString, CancellationToken cancellationToken = default)
        {
            if (string.IsNullOrWhiteSpace(connectionString))
                throw new ArgumentException("连接字符串不能为空", nameof(connectionString));

            lock (_lockObject)
            {
                if (_isConnected)
                {
                    Log("已经连接，先断开现有连接");
                    Disconnect();
                }
            }

            try
            {
                // 解析连接字符串
                ParseConnectionString(connectionString);

                Log($"正在连接到 OPC UA 服务器: {_endpointUrl}");

                // 创建应用程序实例
                await CreateApplicationInstanceAsync(cancellationToken);

                // 创建会话
                await CreateSessionAsync(cancellationToken);

                lock (_lockObject)
                {
                    _isConnected = true;
                    _reconnectAttempts = 0;
                }

                Log("✅ OPC UA 连接成功！");
                OnConnectionStateChanged(true);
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
        /// 解析连接字符串
        /// 格式: opc.tcp://hostname:port/path|username|password|useSecurity
        /// </summary>
        private void ParseConnectionString(string connectionString)
        {
            var parts = connectionString.Split('|');

            _endpointUrl = parts[0].Trim();

            if (parts.Length >= 3)
            {
                _username = parts[1].Trim();
                _password = parts[2].Trim();
                Log($"认证模式: 用户名/密码 ({_username})");
            }
            else
            {
                _username = null;
                _password = null;
                Log("认证模式: 匿名");
            }

            if (parts.Length >= 4 && bool.TryParse(parts[3].Trim(), out bool useSec))
            {
                _useSecurity = useSec;
            }
            else
            {
                _useSecurity = false;
            }

            Log($"安全模式: {(_useSecurity ? "启用" : "禁用")}");
        }

        /// <summary>
        /// 创建应用程序实例
        /// </summary>
        private async Task CreateApplicationInstanceAsync(CancellationToken cancellationToken)
        {
            try
            {
                _application = new ApplicationInstance
                {
                    ApplicationName = "OPC UA Client - OpcPlcConnector",
                    ApplicationType = ApplicationType.Client,
                    ConfigSectionName = "OpcPlcConnector.Client"
                };

                // 创建应用程序配置
                _appConfig = new ApplicationConfiguration
                {
                    ApplicationName = "OPC UA Client - OpcPlcConnector",
                    ApplicationType = ApplicationType.Client,
                    ApplicationUri = $"urn:{System.Net.Dns.GetHostName()}:OpcPlcConnector:Client",
                    ProductUri = "http://opcfoundation.org/OpcPlcConnector/Client",
                    SecurityConfiguration = new SecurityConfiguration
                    {
                        ApplicationCertificate = new CertificateIdentifier
                        {
                            StoreType = "Directory",
                            StorePath = "%CommonApplicationData%/OPC Foundation/CertificateStores/MachineDefault"
                        },
                        TrustedPeerCertificates = new CertificateTrustList
                        {
                            StoreType = "Directory",
                            StorePath = "%CommonApplicationData%/OPC Foundation/CertificateStores/UA Applications"
                        },
                        TrustedIssuerCertificates = new CertificateTrustList
                        {
                            StoreType = "Directory",
                            StorePath = "%CommonApplicationData%/OPC Foundation/CertificateStores/UA Certificate Authorities"
                        },
                        RejectedCertificateStore = new CertificateTrustList
                        {
                            StoreType = "Directory",
                            StorePath = "%CommonApplicationData%/OPC Foundation/CertificateStores/RejectedCertificates"
                        },

                        AutoAcceptUntrustedCertificates = !_useSecurity,
                        AddAppCertToTrustedStore = true,
                        RejectSHA1SignedCertificates = _useSecurity,
                        MinimumCertificateKeySize = (ushort)(_useSecurity ? 2048 : 1024)
                    },

                    TransportConfigurations = new TransportConfigurationCollection(),
                    TransportQuotas = new TransportQuotas
                    {
                        OperationTimeout = 30000,
                        MaxStringLength = 1048576,
                        MaxByteStringLength = 1048576,
                        MaxArrayLength = 65535,
                        MaxMessageSize = 4194304,
                        MaxBufferSize = 65535,
                        ChannelLifetime = 300000,
                        SecurityTokenLifetime = 3600000
                    },

                    ClientConfiguration = new ClientConfiguration
                    {
                        DefaultSessionTimeout = 60000,
                        MinSubscriptionLifetime = 10000
                    },

                    TraceConfiguration = new TraceConfiguration
                    {
                        OutputFilePath = "%CommonApplicationData%/OpcPlcConnector/Logs/OpcUa.log",
                        DeleteOnLoad = true
                    }
                };

                await _appConfig.Validate(ApplicationType.Client);

                // 检查并创建应用程序证书（兼容旧版 SDK）
                bool haveAppCertificate = false;
                try
                {
                    if (_appConfig.SecurityConfiguration.ApplicationCertificate.Certificate == null)
                    {
                        await _appConfig.CertificateValidator.Update(_appConfig);
                    }
                    haveAppCertificate = _appConfig.SecurityConfiguration.ApplicationCertificate.Certificate != null;
                }
                catch
                {
                    // 如果自动创建失败，在非安全模式下可以继续
                    haveAppCertificate = false;
                }

                if (!haveAppCertificate)
                {
                    if (_useSecurity)
                    {
                        throw new InvalidOperationException("安全模式下必须有有效的应用程序证书");
                    }
                    Log("⚠️ 应用程序证书不可用");
                }
                else
                {
                    _clientCertificate = _appConfig.SecurityConfiguration.ApplicationCertificate.Certificate;
                    Log($"✅ 应用程序证书已加载: {_clientCertificate.Subject}");
                }

                _application.ApplicationConfiguration = _appConfig;
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"创建应用程序实例失败: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// 创建会话
        /// </summary>
        private async Task CreateSessionAsync(CancellationToken cancellationToken)
        {
            try
            {
                // 获取可用端点列表
                var endpointConfiguration = EndpointConfiguration.Create(_appConfig);
                endpointConfiguration.OperationTimeout = 30000;

                EndpointDescription endpointDescription = null;
                EndpointDescriptionCollection endpoints = null;

                // 尝试发现端点
                try
                {
                    Log("正在发现服务器端点...");
                    var discoveryUrl = new Uri(_endpointUrl);

                    using (var discoveryClient = DiscoveryClient.Create(discoveryUrl, endpointConfiguration))
                    {
                        endpoints = discoveryClient.GetEndpoints(null);
                        Log($"发现 {endpoints?.Count ?? 0} 个端点");

                        // 打印所有端点用于调试
                        if (endpoints != null)
                        {
                            for (int i = 0; i < endpoints.Count; i++)
                            {
                                Log($"  端点 {i + 1}: {endpoints[i].SecurityMode} - {endpoints[i].SecurityPolicyUri}");
                            }
                        }
                    }
                }
                catch (Exception ex)
                {
                    Log($"⚠️ 端点发现失败: {ex.Message}");
                    Log("尝试使用直接连接...");
                    // 端点发现失败，创建一个默认端点描述
                    endpoints = null;
                }

                // 选择合适的端点
                if (endpoints != null && endpoints.Count > 0)
                {
                    if (_useSecurity)
                    {
                        // 安全模式：选择加密端点
                        endpointDescription = endpoints
                            .Where(e => e.SecurityMode != MessageSecurityMode.None)
                            .OrderByDescending(e => e.SecurityLevel)
                            .FirstOrDefault();

                        if (endpointDescription == null)
                        {
                            Log("⚠️ 未找到加密端点，使用默认端点");
                            endpointDescription = endpoints.FirstOrDefault();
                        }
                    }
                    else
                    {
                        // 非安全模式：优先选择 None 端点
                        endpointDescription = endpoints
                            .FirstOrDefault(e => e.SecurityMode == MessageSecurityMode.None);

                        if (endpointDescription == null)
                        {
                            Log("⚠️ 未找到非加密端点，使用第一个可用端点");
                            endpointDescription = endpoints.FirstOrDefault();
                        }
                    }
                }

                // 如果仍然没有端点描述，手动创建一个
                if (endpointDescription == null)
                {
                    Log("使用手动创建的端点描述");
                    endpointDescription = new EndpointDescription
                    {
                        EndpointUrl = _endpointUrl,
                        SecurityMode = MessageSecurityMode.None,
                        SecurityPolicyUri = SecurityPolicies.None,
                        Server = new ApplicationDescription
                        {
                            ApplicationUri = _endpointUrl,
                            ApplicationName = "Unknown",
                            ApplicationType = ApplicationType.Server,
                            ProductUri = "Unknown"
                        },
                        ServerCertificate = null,
                        UserIdentityTokens = new UserTokenPolicyCollection
                {
                    new UserTokenPolicy(UserTokenType.Anonymous)
                }
                    };
                }

                Log($"选择端点: {endpointDescription.EndpointUrl}");
                Log($"安全模式: {endpointDescription.SecurityMode}");
                Log($"安全策略: {endpointDescription.SecurityPolicyUri ?? "None"}");

                // 创建配置好的端点
                var endpoint = new ConfiguredEndpoint(
                    collection: null,
                    description: endpointDescription,
                    configuration: endpointConfiguration);

                // 确保端点 URL 正确
                endpoint.Description.EndpointUrl = _endpointUrl;

                // 创建用户身份
                IUserIdentity userIdentity;
                if (!string.IsNullOrEmpty(_username) && !string.IsNullOrEmpty(_password))
                {
                    userIdentity = new UserIdentity(_username, _password);
                    Log($"使用用户名/密码认证: {_username}");
                }
                else
                {
                    userIdentity = new UserIdentity(new AnonymousIdentityToken());
                    Log("使用匿名认证");
                }

                // 创建会话
                Log("正在创建会话...");

                try
                {
                    _session = await Session.Create(
                        configuration: _appConfig,
                        endpoint: endpoint,
                        updateBeforeConnect: false,
                        checkDomain: false,
                        sessionName: $"OpcPlcConnector_{DateTime.Now:yyyyMMddHHmmss}",
                        sessionTimeout: 300000,
                        identity: userIdentity,
                        preferredLocales: new[] { "zh-CN", "en-US" });
                }
                catch (Exception sessionEx)
                {
                    Log($"❌ 会话创建失败: {sessionEx.Message}");

                    // 如果是 BadUnexpectedError，尝试使用更简单的参数
                    if (sessionEx.Message.Contains("BadUnexpectedError"))
                    {
                        Log("尝试使用简化参数重新连接...");

                        _session = await Session.Create(
                            configuration: _appConfig,
                            endpoint: endpoint,
                            updateBeforeConnect: false,
                            sessionName: $"OpcPlcConnector_{DateTime.Now:yyyyMMddHHmmss}",
                            sessionTimeout: 300000,
                            identity: userIdentity,
                            preferredLocales: null);
                    }
                    else
                    {
                        throw;
                    }
                }

                if (_session == null)
                {
                    throw new InvalidOperationException("会话创建返回 null");
                }

                // 设置会话保活处理
                _session.KeepAlive += Session_KeepAlive;
                _session.KeepAliveInterval = 5000;  // ✅ 建议添加：每5秒心跳
                _session.MinPublishRequestCount = 3;

                Log($"✅ 会话创建成功 (SessionId: {_session.SessionId}, Timeout: {_session.SessionTimeout}ms)");
            }
            catch (Exception ex)
            {
                string detailedMessage = $"创建会话失败: {ex.Message}";

                // 添加常见错误的提示
                if (ex.Message.Contains("BadUnexpectedError"))
                {
                    detailedMessage += "\n\n可能的原因：";
                    detailedMessage += "\n1. 服务器版本不兼容";
                    detailedMessage += "\n2. 证书配置问题";
                    detailedMessage += "\n3. 服务器未正确启动";
                    detailedMessage += "\n\n建议：";
                    detailedMessage += "\n• 确认服务器正在运行";
                    detailedMessage += "\n• 尝试重启服务器";
                    detailedMessage += "\n• 检查服务器日志";
                }
                else if (ex.Message.Contains("BadSecureChannelClosed"))
                {
                    detailedMessage += "\n\n可能的原因：";
                    detailedMessage += "\n1. OPC UA 服务器未运行或地址错误";
                    detailedMessage += "\n2. 服务器不支持当前的安全模式";
                    detailedMessage += "\n3. 网络连接问题";
                }
                else if (ex.Message.Contains("BadCertificate"))
                {
                    detailedMessage += "\n\n证书相关错误，建议取消勾选「启用安全连接」";
                }

                Log($"❌ {detailedMessage}");
                throw new InvalidOperationException(detailedMessage, ex);
            }
        }

        /// <summary>
        /// 会话保活事件处理
        /// </summary>
        private void Session_KeepAlive(ISession session, KeepAliveEventArgs e)
        {
            try
            {
                if (e.Status != null && ServiceResult.IsNotGood(e.Status))
                {
                    Log($"⚠️ 会话保活失败: {e.Status}");

                    // 检查是否是连接断开错误
                    if (e.Status.Code == StatusCodes.BadServerNotConnected ||
                        e.Status.Code == StatusCodes.BadNoCommunication ||
                        e.Status.Code == StatusCodes.BadSessionIdInvalid)
                    {
                        lock (_lockObject)
                        {
                            _isConnected = false;
                        }

                        Log("❌ 服务器连接已断开");
                        OnConnectionStateChanged(false);

                        // 触发自动重连
                        if (_autoReconnect)
                        {
                            TriggerReconnect();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log($"⚠️ 会话保活处理异常: {ex.Message}");
            }
        }

        #endregion

        #region 断开连接

        /// <summary>
        /// 断开连接
        /// </summary>
        public void Disconnect()
        {
            lock (_lockObject)
            {
                if (!_isConnected && _session == null) return;

                try
                {
                    Log("正在断开 OPC UA 连接...");

                    // 停止重连定时器
                    StopReconnectTimer();

                    // 移除所有订阅
                    UnsubscribeAll();

                    // 关闭会话
                    CloseSession();

                    _isConnected = false;

                    Log("✅ OPC UA 连接已断开");
                    OnConnectionStateChanged(false);
                }
                catch (Exception ex)
                {
                    Log($"⚠️ 断开连接时出错: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// 移除所有订阅
        /// </summary>
        private void UnsubscribeAll()
        {
            try
            {
                // 移除监控项事件
                foreach (var monitoredItem in _monitoredItems.Values)
                {
                    try
                    {
                        monitoredItem.Notification -= MonitoredItem_Notification;
                    }
                    catch { }
                }
                _monitoredItems.Clear();

                // 移除订阅
                foreach (var subscription in _subscriptions.Values)
                {
                    try
                    {
                        if (_session != null && _session.Connected)
                        {
                            subscription.RemoveItems(subscription.MonitoredItems);
                            subscription.Delete(true);
                        }
                        subscription.Dispose();
                    }
                    catch { }
                }
                _subscriptions.Clear();
            }
            catch (Exception ex)
            {
                Log($"⚠️ 移除订阅时出错: {ex.Message}");
            }
        }

        /// <summary>
        /// 关闭会话
        /// </summary>
        private void CloseSession()
        {
            if (_session != null)
            {
                try
                {
                    _session.KeepAlive -= Session_KeepAlive;

                    if (_session.Connected)
                    {
                        _session.Close();
                    }

                    _session.Dispose();
                    _session = null;
                }
                catch (Exception ex)
                {
                    Log($"⚠️ 关闭会话时出错: {ex.Message}");
                }
            }
        }

        #endregion

        #region 重连机制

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

                // 清理旧连接
                CloseSession();

                // 尝试重新连接
                string connectionString = _endpointUrl;
                if (!string.IsNullOrEmpty(_username))
                {
                    connectionString += $"|{_username}|{_password}|{_useSecurity}";
                }

                await ConnectAsync(connectionString, _reconnectCts.Token);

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

        #region 读写方法
        // ============================================
        // OpcUaCommunicator.cs - 修复 Read 和 ReadMultiple 方法
        // ============================================
        // 替换第 713-762 行

        /// <summary>
        /// 同步读取单个标签（带超时控制）
        /// </summary>
        // 替换 Read 方法（第 713-723 行）
        /// <summary>
        /// 同步读取单个标签（完全同步，不使用异步）
        /// </summary>
        public object Read(string tagPath, Type dataType)
        {
            EnsureConnected();

            try
            {
                Log($"📖 读取标签: {tagPath}");

                // 1. 解析 NodeId
                var nodeId = GetNodeId(tagPath);

                // 2. 直接调用同步方法（像 OPC DA 一样）
                var value = _session.ReadValue(nodeId);

                // 3. 检查状态
                if (StatusCode.IsGood(value.StatusCode))
                {
                    if (value.Value != null)
                    {
                        var converted = ConvertValue(value.Value, dataType);
                        Log($"✅ 读取成功: {converted}");
                        return converted;
                    }
                    else
                    {
                        Log("⚠️ 读取成功但值为 null");
                        return null;
                    }
                }
                else
                {
                    throw new InvalidOperationException($"读取失败，状态码: {value.StatusCode}");
                }
            }
            catch (Exception ex)
            {
                Log($"❌ 读取失败: {ex.Message}");
                throw new InvalidOperationException($"读取失败: {ex.Message}", ex);
            }
        }


        /// <summary>
        /// 异步读取单个标签
        /// </summary>
        /// <summary>
        /// 异步读取单个标签（带详细日志）
        /// </summary>
        public async Task<object> ReadAsync(string tagPath, Type dataType, CancellationToken cancellationToken = default)
        {
            EnsureConnected();

            try
            {
                Log($"开始读取标签: {tagPath}, 目标类型: {dataType.Name}");

                // 解析 NodeId
                NodeId nodeId = GetNodeId(tagPath);
                Log($"解析后的 NodeId: {nodeId}");
                Log($"  命名空间索引: {nodeId.NamespaceIndex}");
                Log($"  标识符类型: {nodeId.IdType}");
                Log($"  标识符: {nodeId.Identifier}");

                // 读取值
                Log("正在调用 _session.ReadValue...");
                DataValue value = await Task.Run(() => _session.ReadValue(nodeId), cancellationToken);

                // 检查结果
                Log($"读取完成，状态码: {value.StatusCode}");
                Log($"  状态码数值: {value.StatusCode.Code}");
                Log($"  是否成功: {StatusCode.IsGood(value.StatusCode)}");

                if (value.Value != null)
                {
                    Log($"  返回值: {value.Value}");
                    Log($"  返回值类型: {value.Value.GetType().FullName}");
                }
                else
                {
                    Log("  返回值为 null");
                }

                if (StatusCode.IsGood(value.StatusCode))
                {
                    if (value.Value != null)
                    {
                        var converted = ConvertValue(value.Value, dataType);
                        Log($"✅ 读取成功，转换后的值: {converted} ({dataType.Name})");
                        return converted;
                    }
                    else
                    {
                        Log("⚠️ 状态码正常但值为 null");
                        return null;
                    }
                }
                else
                {
                    string errorMsg = $"读取失败，状态码: {value.StatusCode} ({value.StatusCode.Code})";
                    Log($"❌ {errorMsg}");
                    throw new InvalidOperationException(errorMsg);
                }
            }
            catch (Exception ex)
            {
                Log($"❌ 读取标签 '{tagPath}' 异常: {ex.GetType().Name}: {ex.Message}");
                if (ex.InnerException != null)
                {
                    Log($"   内部异常: {ex.InnerException.Message}");
                }
                throw new InvalidOperationException($"读取失败: {ex.Message}", ex);
            }
        }


        /// <summary>
        /// 批量读取标签（同步方法，带超时控制）
        /// </summary>
        // 替换 ReadMultiple 方法（第 756-762 行）
        /// <summary>
        /// 批量读取标签（完全同步）
        /// </summary>
        public Dictionary<string, object> ReadMultiple(Dictionary<string, Type> tags)
        {
            EnsureConnected();

            try
            {
                Log($"📚 批量读取 {tags.Count} 个标签");

                // 1. 构建读取请求
                var nodesToRead = new ReadValueIdCollection();
                var tagPaths = new string[tags.Count];
                var dataTypes = new Type[tags.Count];

                int index = 0;
                foreach (var tag in tags)
                {
                    tagPaths[index] = tag.Key;
                    dataTypes[index] = tag.Value;

                    nodesToRead.Add(new ReadValueId
                    {
                        NodeId = GetNodeId(tag.Key),
                        AttributeId = Attributes.Value
                    });

                    index++;
                }

                // 2. 直接调用同步方法
                DataValueCollection results;
                DiagnosticInfoCollection diagnosticInfos;

                _session.Read(
                    requestHeader: null,
                    maxAge: 0,
                    timestampsToReturn: TimestampsToReturn.Both,
                    nodesToRead: nodesToRead,
                    results: out results,
                    diagnosticInfos: out diagnosticInfos);

                // 3. 解析结果
                var resultDict = new Dictionary<string, object>();

                for (int i = 0; i < results.Count; i++)
                {
                    var tagPath = tagPaths[i];
                    var dataType = dataTypes[i];
                    var result = results[i];

                    if (StatusCode.IsGood(result.StatusCode) && result.Value != null)
                    {
                        resultDict[tagPath] = ConvertValue(result.Value, dataType);
                    }
                    else
                    {
                        Log($"⚠️ 标签 {tagPath} 读取失败: {result.StatusCode}");
                        resultDict[tagPath] = null;
                    }
                }

                Log($"✅ 成功读取 {resultDict.Count}/{tags.Count} 个标签");
                return resultDict;
            }
            catch (Exception ex)
            {
                Log($"❌ 批量读取失败: {ex.Message}");
                throw new InvalidOperationException($"批量读取失败: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// 异步批量读取标签（性能优化 - 单次网络请求）
        /// </summary>
        public async Task<Dictionary<string, object>> ReadMultipleAsync(
            Dictionary<string, Type> tags,
            CancellationToken cancellationToken = default)
        {
            EnsureConnected();

            if (tags == null || tags.Count == 0)
                return new Dictionary<string, object>();

            try
            {
                // 构建读取请求
                var nodesToRead = new ReadValueIdCollection();
                foreach (var tag in tags)
                {
                    nodesToRead.Add(new ReadValueId
                    {
                        NodeId = GetNodeId(tag.Key),
                        AttributeId = Attributes.Value
                    });
                }

                // 批量读取（单次网络请求）
                DataValueCollection results = null;
                DiagnosticInfoCollection diagnosticInfos = null;

                await Task.Run(() =>
                {
                    _session.Read(
                        requestHeader: null,
                        maxAge: 0,
                        timestampsToReturn: TimestampsToReturn.Neither,
                        nodesToRead: nodesToRead,
                        results: out results,
                        diagnosticInfos: out diagnosticInfos);
                }, cancellationToken);

                // 解析结果
                var resultDict = new Dictionary<string, object>();
                var tagList = tags.ToList();

                for (int i = 0; i < results.Count; i++)
                {
                    string tagPath = tagList[i].Key;
                    Type targetType = tagList[i].Value;

                    if (StatusCode.IsGood(results[i].StatusCode))
                    {
                        resultDict[tagPath] = ConvertValue(results[i].Value, targetType);
                    }
                    else
                    {
                        resultDict[tagPath] = null;
                        Log($"⚠️ 标签 '{tagPath}' 读取失败: {results[i].StatusCode}");
                    }
                }

                return resultDict;
            }
            catch (Exception ex)
            {
                Log($"❌ 批量读取失败: {ex.Message}");
                throw new InvalidOperationException($"批量读取失败: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// 写入单个标签（同步方法 - IPlcCommunicator 接口兼容）
        /// </summary>
        public void Write(string tagPath, object value)
        {
            try
            {
                WriteAsync(tagPath, value).Wait();
            }
            catch (AggregateException ex)
            {
                throw ex.InnerException ?? ex;
            }
        }

        /// <summary>
        /// 异步写入单个标签
        /// </summary>
        public async Task WriteAsync(string tagPath, object value, CancellationToken cancellationToken = default)
        {
            EnsureConnected();

            if (value == null)
                throw new ArgumentNullException(nameof(value));

            try
            {
                var nodeId = GetNodeId(tagPath);
                var writeValue = new WriteValue
                {
                    NodeId = nodeId,
                    AttributeId = Attributes.Value,
                    Value = new DataValue(new Variant(value))
                };

                var writeValues = new WriteValueCollection { writeValue };

                StatusCodeCollection results = null;
                DiagnosticInfoCollection diagnosticInfos = null;

                await Task.Run(() =>
                {
                    _session.Write(
                        requestHeader: null,
                        nodesToWrite: writeValues,
                        results: out results,
                        diagnosticInfos: out diagnosticInfos);
                }, cancellationToken);

                if (!StatusCode.IsGood(results[0]))
                {
                    throw new InvalidOperationException($"写入失败，状态码: {results[0]}");
                }

                Log($"✅ 写入成功: {tagPath} = {value}");
            }
            catch (Exception ex)
            {
                Log($"❌ 写入标签 '{tagPath}' 失败: {ex.Message}");
                throw new InvalidOperationException($"写入失败: {ex.Message}", ex);
            }
        }

        #endregion

        #region 订阅方法

        /// <summary>
        /// 订阅标签变化（IPlcCommunicator 接口兼容）
        /// </summary>
        public void Subscribe(string tagPath, Type dataType, int updateRate, Action<TagValueEventArgs> callback)
        {
            EnsureConnected();

            lock (_lockObject)
            {
                try
                {
                    if (_monitoredItems.ContainsKey(tagPath))
                    {
                        Log($"⚠️ 标签 '{tagPath}' 已经被订阅");
                        return;
                    }

                    // 创建或获取订阅对象（相同更新率共享订阅）
                    Subscription subscription;
                    string subscriptionKey = $"Sub_{updateRate}";

                    if (!_subscriptions.ContainsKey(subscriptionKey))
                    {
                        subscription = new Subscription(_session.DefaultSubscription)
                        {
                            PublishingInterval = updateRate,
                            PublishingEnabled = true,
                            KeepAliveCount = 10,
                            LifetimeCount = 1000,
                            Priority = 0,
                            MaxNotificationsPerPublish = 0
                        };

                        _session.AddSubscription(subscription);
                        subscription.Create();
                        _subscriptions[subscriptionKey] = subscription;

                        Log($"✅ 创建新订阅，更新间隔: {updateRate}ms");
                    }
                    else
                    {
                        subscription = _subscriptions[subscriptionKey];
                    }

                    // 创建监控项
                    var monitoredItem = new MonitoredItem(subscription.DefaultItem)
                    {
                        StartNodeId = GetNodeId(tagPath),
                        AttributeId = Attributes.Value,
                        DisplayName = tagPath,
                        SamplingInterval = updateRate,
                        QueueSize = 10,
                        DiscardOldest = true
                    };

                    // 设置回调
                    monitoredItem.Notification += (item, e) =>
                    {
                        try
                        {
                            var notification = e.NotificationValue as MonitoredItemNotification;
                            if (notification != null)
                            {
                                var value = ConvertValue(notification.Value.WrappedValue.Value, dataType);

                                callback?.Invoke(new TagValueEventArgs
                                {
                                    TagName = tagPath,
                                    Value = value,
                                    Timestamp = notification.Value.SourceTimestamp,
                                    Quality = notification.Value.StatusCode.ToString()
                                });
                            }
                        }
                        catch (Exception ex)
                        {
                            Log($"❌ 订阅回调错误 [{tagPath}]: {ex.Message}");
                        }
                    };

                    subscription.AddItem(monitoredItem);
                    subscription.ApplyChanges();

                    _monitoredItems[tagPath] = monitoredItem;

                    Log($"✅ 已订阅标签: {tagPath} (更新间隔: {updateRate}ms)");
                }
                catch (Exception ex)
                {
                    Log($"❌ 订阅标签 '{tagPath}' 失败: {ex.Message}");
                    throw new InvalidOperationException($"订阅失败: {ex.Message}", ex);
                }
            }
        }

        /// <summary>
        /// 取消订阅
        /// </summary>
        public void Unsubscribe(string tagPath)
        {
            lock (_lockObject)
            {
                try
                {
                    if (_monitoredItems.TryGetValue(tagPath, out var monitoredItem))
                    {
                        monitoredItem.Notification -= MonitoredItem_Notification;

                        var subscription = monitoredItem.Subscription;
                        if (subscription != null && _session != null && _session.Connected)
                        {
                            subscription.RemoveItem(monitoredItem);
                            subscription.ApplyChanges();
                        }

                        _monitoredItems.Remove(tagPath);
                        Log($"✅ 已取消订阅标签: {tagPath}");
                    }
                }
                catch (Exception ex)
                {
                    Log($"⚠️ 取消订阅标签 '{tagPath}' 时出错: {ex.Message}");
                }
            }
        }

        /// <summary>
        /// 监控项通知事件处理（预留扩展）
        /// </summary>
        private void MonitoredItem_Notification(MonitoredItem item, MonitoredItemNotificationEventArgs e)
        {
            // 预留用于未来扩展
        }

        #endregion

        #region 浏览方法

        /// <summary>
        /// 浏览节点（同步方法 - IPlcCommunicator 接口兼容）
        /// </summary>
      /// 替换 Browse 方法（第 1045-1055 行）
/// <summary>
/// 同步浏览节点（完全同步，不使用异步）
/// </summary>
public BrowseResult[] Browse(string parentPath = null)
        {
            EnsureConnected();

            try
            {
                Log($"🔍 浏览节点: {parentPath ?? "根节点"}");

                // 1. 确定起始节点
                NodeId nodeId = string.IsNullOrEmpty(parentPath)
                    ? ObjectIds.ObjectsFolder
                    : GetNodeId(parentPath);

                // 2. 配置浏览参数
                var browseDescription = new BrowseDescription
                {
                    NodeId = nodeId,
                    BrowseDirection = BrowseDirection.Forward,
                    ReferenceTypeId = ReferenceTypeIds.HierarchicalReferences,
                    IncludeSubtypes = true,
                    NodeClassMask = (uint)(NodeClass.Object | NodeClass.Variable),
                    ResultMask = (uint)BrowseResultMask.All
                };

                // 3. 直接调用同步方法（像 OPC DA 一样）
                BrowseResultCollection browseResults;
                DiagnosticInfoCollection diagnosticInfos;

                _session.Browse(
                    requestHeader: null,
                    view: null,
                    nodesToBrowse: new BrowseDescriptionCollection { browseDescription },
                    requestedMaxReferencesPerNode: 1000,
                    results: out browseResults,
                    diagnosticInfos: out diagnosticInfos);

                // 4. 检查结果
                if (browseResults == null || browseResults.Count == 0)
                {
                    Log("⚠️ 未找到任何节点");
                    return new BrowseResult[0];
                }

                var references = browseResults[0].References;

                if (references == null || references.Count == 0)
                {
                    Log("⚠️ 节点列表为空");
                    return new BrowseResult[0];
                }

                // 5. 转换结果
                var results = new BrowseResult[references.Count];
                for (int i = 0; i < references.Count; i++)
                {
                    var reference = references[i];
                    results[i] = new BrowseResult
                    {
                        Name = reference.DisplayName?.Text ?? reference.BrowseName?.Name ?? "Unknown",
                        FullPath = reference.NodeId.ToString(),
                        HasChildren = reference.NodeClass == NodeClass.Object,
                        IsReadable = reference.NodeClass == NodeClass.Variable
                    };
                }

                Log($"✅ 找到 {results.Length} 个节点");
                return results;
            }
            catch (Exception ex)
            {
                Log($"❌ 浏览失败: {ex.Message}");
                throw new InvalidOperationException($"浏览失败: {ex.Message}", ex);
            }
        }

        /// <summary>
        /// 异步浏览节点
        /// </summary>
        public async Task<BrowseResult[]> BrowseAsync(string parentPath = null, CancellationToken cancellationToken = default)
        {
            EnsureConnected();

            try
            {
                NodeId nodeId = string.IsNullOrEmpty(parentPath)
                    ? ObjectIds.ObjectsFolder
                    : GetNodeId(parentPath);

                var browseDescription = new BrowseDescription
                {
                    NodeId = nodeId,
                    BrowseDirection = BrowseDirection.Forward,
                    ReferenceTypeId = ReferenceTypeIds.HierarchicalReferences,
                    IncludeSubtypes = true,
                    NodeClassMask = (uint)(NodeClass.Object | NodeClass.Variable),
                    ResultMask = (uint)BrowseResultMask.All
                };

                ReferenceDescriptionCollection references = null;
                byte[] continuationPoint = null;

                await Task.Run(() =>
                {
                    BrowseResultCollection browseResults;
                    DiagnosticInfoCollection diagnosticInfos;

                    _session.Browse(
                        requestHeader: null,
                        view: null,
                        nodesToBrowse: new BrowseDescriptionCollection { browseDescription },
                        requestedMaxReferencesPerNode: 0,
                        results: out browseResults,
                        diagnosticInfos: out diagnosticInfos);

                    references = browseResults[0].References;
                    continuationPoint = browseResults[0].ContinuationPoint;
                }, cancellationToken);

                var results = new List<BrowseResult>();

                if (references != null)
                {
                    foreach (var reference in references)
                    {
                        results.Add(new BrowseResult
                        {
                            Name = reference.DisplayName.Text,
                            FullPath = reference.NodeId.ToString(),
                            HasChildren = reference.NodeClass == NodeClass.Object,
                            IsReadable = reference.NodeClass == NodeClass.Variable
                        });
                    }
                }

                return results.ToArray();
            }
            catch (Exception ex)
            {
                Log($"❌ 浏览节点失败: {ex.Message}");
                throw new InvalidOperationException($"浏览失败: {ex.Message}", ex);
            }
        }

        #endregion

        #region 辅助方法

        /// <summary>
        /// 将字符串路径转换为NodeId
        /// 支持的格式:
        /// 1. ns=2;s=Device1.Tag1 (标准格式)
        /// 2. 2:Device1.Tag1 (简化格式)
        /// 3. Device1.Tag1 (默认 ns=2)
        /// </summary>
        /// <summary>
        /// 改进的 GetNodeId 方法（带日志）
        /// </summary>
        private NodeId GetNodeId(string tagPath)
        {
            try
            {
                Log($"解析 NodeId: {tagPath}");

                // 标准格式: ns=2;s=Channel1.Device1.Tag1
                if (tagPath.Contains("ns=") || tagPath.Contains("i=") ||
                    tagPath.Contains("s=") || tagPath.Contains("g=") || tagPath.Contains("b="))
                {
                    Log("  识别为标准格式");
                    NodeId nodeId = NodeId.Parse(tagPath);
                    return nodeId;
                }

                // 简化格式: 2:Channel1.Device1.Tag1
                if (tagPath.Contains(":"))
                {
                    Log("  识别为简化格式（命名空间:标识符）");
                    var parts = tagPath.Split(new[] { ':' }, 2);
                    if (int.TryParse(parts[0], out int namespaceIndex))
                    {
                        Log($"  命名空间: {namespaceIndex}, 标识符: {parts[1]}");
                        return new NodeId(parts[1], (ushort)namespaceIndex);
                    }
                }

                // 默认命名空间2（KEPServerEX 默认）
                Log($"  使用默认命名空间2，标识符: {tagPath}");
                return new NodeId(tagPath, 2);
            }
            catch (Exception ex)
            {
                Log($"❌ NodeId 解析失败: {ex.Message}");
                throw new ArgumentException($"无效的 NodeId 格式: {tagPath}", ex);
            }
        }

        /// <summary>
        /// 类型转换
        /// </summary>
        private object ConvertValue(object value, Type targetType)
        {
            if (value == null) return null;

            try
            {
                if (value.GetType() == targetType)
                    return value;

                if (targetType == typeof(int) || targetType == typeof(Int32))
                    return Convert.ToInt32(value);
                else if (targetType == typeof(short) || targetType == typeof(Int16))
                    return Convert.ToInt16(value);
                else if (targetType == typeof(long) || targetType == typeof(Int64))
                    return Convert.ToInt64(value);
                else if (targetType == typeof(float) || targetType == typeof(Single))
                    return Convert.ToSingle(value);
                else if (targetType == typeof(double) || targetType == typeof(Double))
                    return Convert.ToDouble(value);
                else if (targetType == typeof(bool) || targetType == typeof(Boolean))
                    return Convert.ToBoolean(value);
                else if (targetType == typeof(string))
                    return value.ToString();
                else
                    return value;
            }
            catch (Exception ex)
            {
                Log($"⚠️ 类型转换失败 ({value.GetType()} -> {targetType}): {ex.Message}");
                return value;
            }
        }

        /// <summary>
        /// 确保已连接
        /// </summary>
        private void EnsureConnected()
        {
            if (!IsConnected)
                throw new InvalidOperationException("未连接到 OPC UA 服务器");
        }

        /// <summary>
        /// 日志输出
        /// </summary>
        private void Log(string message)
        {
            LogMessage?.Invoke(this, $"[OPC UA] {message}");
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
            ReconnectAttempt?.Invoke(this, new ReconnectEventArgs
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
                    Disconnect();

                    // 释放资源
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

    #region 事件参数类

    /// <summary>
    /// 重连事件参数
    /// </summary>
    public class ReconnectEventArgs : EventArgs
    {
        /// <summary>
        /// 当前重连尝试次数
        /// </summary>
        public int CurrentAttempt { get; set; }

        /// <summary>
        /// 最大重连次数
        /// </summary>
        public int MaxAttempts { get; set; }

        /// <summary>
        /// 重连进度百分比
        /// </summary>
        public double Progress => (double)CurrentAttempt / MaxAttempts * 100;
    }

    #endregion
}