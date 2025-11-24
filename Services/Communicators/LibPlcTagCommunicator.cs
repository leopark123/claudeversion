using System;
using System.Collections.Generic;
using System.Threading;
using libplctag;
using libplctag.DataTypes;

namespace OpcPlcConnector.Services.Communicators
{
    /// <summary>
    /// LibPlcTag通信器 - 基于官方API文档的正确实现
    /// </summary>
    public class LibPlcTagCommunicator : IPlcCommunicator
    {
        private string _gateway;
        private string _path;
        private PlcType _plcType;
        private Protocol _protocol;
        private int _timeout = 5000;

        private Dictionary<string, object> _tagCache = new Dictionary<string, object>();
        private Dictionary<string, Timer> _subscriptions = new Dictionary<string, Timer>();
        private Dictionary<string, object> _lastValues = new Dictionary<string, object>();
        private bool _isConnected;
        private readonly object _lockObject = new object();

        public bool IsConnected => _isConnected;
        public bool CanBrowse => false;

        public event EventHandler<string> LogMessage;

        public void Connect(string connectionString)
        {
            lock (_lockObject)
            {
                try
                {
                    // 解析连接字符串: IP|Path|Type|Protocol
                    var parts = connectionString.Split('|');
                    if (parts.Length < 4)
                        throw new ArgumentException("连接字符串格式错误，应为: IP|Path|PlcType|Protocol");

                    _gateway = parts[0].Trim();
                    _path = parts[1].Trim();

                    if (!Enum.TryParse(parts[2].Trim(), true, out _plcType))
                        throw new ArgumentException($"无效的PLC类型: {parts[2]}");

                    if (!Enum.TryParse(parts[3].Trim(), true, out _protocol))
                        throw new ArgumentException($"无效的协议类型: {parts[3]}");

                    if (string.IsNullOrWhiteSpace(_gateway))
                        throw new ArgumentException("IP地址不能为空");

                    Log($"正在连接到 {_gateway}...");
                    Log($"参数: Path={_path}, PLC类型={_plcType}, 协议={_protocol}");

                    // ✅ 根据官方文档的正确验证方法：
                    // 1. 创建一个测试Tag（不需要真实存在的Tag名）
                    // 2. Initialize() 会自动尝试读取，此时建立连接
                    // 3. 轮询 GetStatus() 直到不是 PENDING
                    // 4. 检查最终状态码

                    Tag<DintPlcMapper, int> testTag = null;
                    try
                    {
                        testTag = new Tag<DintPlcMapper, int>
                        {
                            Gateway = _gateway,
                            Path = _path,
                            PlcType = _plcType,
                            Protocol = _protocol,
                            Name = "ConnectionTest",  // 用于测试连接的虚拟Tag
                            Timeout = TimeSpan.FromMilliseconds(_timeout)
                        };

                        // Initialize会尝试建立连接并自动读取
                        testTag.Initialize();

                        // 轮询GetStatus()直到操作完成
                        Status status;
                        int elapsedMs = 0;
                        int pollInterval = 100;

                        do
                        {
                            status = testTag.GetStatus();

                            if (status == Status.Pending)
                            {
                                Thread.Sleep(pollInterval);
                                elapsedMs += pollInterval;

                                if (elapsedMs >= _timeout)
                                {
                                    throw new TimeoutException($"连接超时({_timeout}ms)");
                                }
                            }
                        } while (status == Status.Pending);

                        // 检查最终状态
                        if (status == Status.Ok)
                        {
                            // 连接成功
                            _isConnected = true;
                            Log($"✅ 连接成功！");
                        }
                        else
                        {
                            // 连接失败
                            _isConnected = false;
                            string errorMsg = GetFriendlyError(status);
                            Log($"❌ 连接失败: {errorMsg}");
                            throw new InvalidOperationException($"连接失败: {errorMsg}");
                        }

                        testTag.Dispose();
                    }
                    catch (TimeoutException)
                    {
                        testTag?.Dispose();
                        _isConnected = false;
                        throw new InvalidOperationException($"连接超时: 无法在{_timeout}ms内连接到 {_gateway}，请检查IP地址和网络");
                    }
                    catch (Exception ex)
                    {
                        testTag?.Dispose();
                        _isConnected = false;

                        string errorMsg = ex.Message;
                        if (errorMsg.Contains("PLCTAG_ERR"))
                        {
                            errorMsg = $"PLC错误: {errorMsg}";
                        }

                        Log($"❌ 连接异常: {errorMsg}");
                        throw new InvalidOperationException($"连接失败: {errorMsg}", ex);
                    }
                }
                catch (Exception ex)
                {
                    _isConnected = false;
                    if (!(ex is InvalidOperationException || ex is ArgumentException))
                    {
                        Log($"❌ 连接失败: {ex.Message}");
                        throw new InvalidOperationException($"连接失败: {ex.Message}", ex);
                    }
                    throw;
                }
            }
        }

        /// <summary>
        /// 根据Status状态码返回友好的错误信息
        /// </summary>
        private string GetFriendlyError(Status status)
        {
            switch (status)
            {
                case Status.Ok:
                    return "成功";
                case Status.Pending:
                    return "操作进行中";

                // 网络/连接错误
                case Status.ErrorTimeout:
                    return $"连接超时: 无法连接到 {_gateway}，请检查:\n1. IP地址是否正确\n2. PLC是否在线\n3. 网络是否通畅";

                case Status.ErrorBadGateway:
                    return $"无法到达网关: {_gateway} 不可达";

                case Status.ErrorBadConnection:
                    return "连接参数错误或连接已断开";

                case Status.ErrorNotFound:
                    return $"未找到设备: {_gateway} 无响应";

                // 参数错误
                case Status.ErrorBadParam:
                    return $"参数错误: Path='{_path}' 或 PLC类型='{_plcType}' 可能不正确\n常用Path格式: '1,0' (Slot 1, Port 0)";

                case Status.ErrorBadConfig:
                    return "配置错误: 请检查PLC类型和协议设置";

                // 数据/设备错误  
                case Status.ErrorBadDevice:
                    return "设备错误: 目标地址的设备不存在";

                case Status.ErrorBadData:
                    return "数据错误: 无法处理PLC返回的数据";

                case Status.ErrorBadReply:
                    return "响应错误: PLC返回了意外的响应";

                case Status.ErrorBadStatus:
                    return "状态错误: PLC处于异常状态";

                // 其他错误
                case Status.ErrorNoData:
                    return "无数据: PLC没有返回数据";

                case Status.ErrorNotAllowed:
                    return "操作不允许: 可能是权限问题";

                case Status.ErrorNotImplemented:
                    return "功能不支持: 该PLC不支持此操作";

                case Status.ErrorUnsupported:
                    return "不支持的操作";

                default:
                    return $"未知错误: {status} ({(int)status})";
            }
        }

        public void Disconnect()
        {
            lock (_lockObject)
            {
                if (!_isConnected) return;

                try
                {
                    Log("正在断开连接...");

                    foreach (var timer in _subscriptions.Values)
                    {
                        timer?.Dispose();
                    }
                    _subscriptions.Clear();
                    _lastValues.Clear();

                    foreach (var tagObj in _tagCache.Values)
                    {
                        try
                        {
                            (tagObj as IDisposable)?.Dispose();
                        }
                        catch (Exception ex)
                        {
                            Log($"释放Tag失败: {ex.Message}");
                        }
                    }
                    _tagCache.Clear();

                    _isConnected = false;
                    Log("连接已断开");
                }
                catch (Exception ex)
                {
                    Log($"断开连接时出错: {ex.Message}");
                    throw;
                }
            }
        }

        public object Read(string tagPath, Type dataType)
        {
            EnsureConnected();

            try
            {
                if (dataType == typeof(int) || dataType == typeof(Int32))
                    return ReadT<DintPlcMapper, int>(tagPath);
                else if (dataType == typeof(short) || dataType == typeof(Int16))
                    return ReadT<IntPlcMapper, short>(tagPath);
                else if (dataType == typeof(float) || dataType == typeof(Single))
                    return ReadT<RealPlcMapper, float>(tagPath);
                else if (dataType == typeof(double) || dataType == typeof(Double))
                    return (double)ReadT<RealPlcMapper, float>(tagPath);
                else if (dataType == typeof(bool) || dataType == typeof(Boolean))
                    return ReadT<BoolPlcMapper, bool>(tagPath);
                else
                    throw new NotSupportedException($"不支持的数据类型: {dataType.Name}");
            }
            catch (Exception ex)
            {
                Log($"❌ 读取标签 '{tagPath}' 失败: {ex.Message}");
                throw new InvalidOperationException($"读取失败: {ex.Message}", ex);
            }
        }

        private V ReadT<M, V>(string path) where M : IPlcMapper<V>, new() where V : struct
        {
            var tag = GetOrCreateTag<M, V>(path);
            tag.Read();
            return tag.Value;
        }

        public void Write(string tagPath, object value)
        {
            EnsureConnected();

            if (value == null)
                throw new ArgumentNullException(nameof(value));

            try
            {
                if (value is int i)
                    WriteT<DintPlcMapper, int>(tagPath, i);
                else if (value is short s)
                    WriteT<IntPlcMapper, short>(tagPath, s);
                else if (value is float f)
                    WriteT<RealPlcMapper, float>(tagPath, f);
                else if (value is double d)
                    WriteT<RealPlcMapper, float>(tagPath, (float)d);
                else if (value is bool b)
                    WriteT<BoolPlcMapper, bool>(tagPath, b);
                else
                    throw new NotSupportedException($"不支持的数据类型: {value.GetType().Name}");
            }
            catch (Exception ex)
            {
                Log($"❌ 写入标签 '{tagPath}' 失败: {ex.Message}");
                throw new InvalidOperationException($"写入失败: {ex.Message}", ex);
            }
        }

        private void WriteT<M, V>(string path, V val) where M : IPlcMapper<V>, new() where V : struct
        {
            var tag = GetOrCreateTag<M, V>(path);
            tag.Value = val;
            tag.Write();
        }

        // 【新增】满足接口定义，LibPlcTag 暂时使用循环实现
        public Dictionary<string, object> ReadMultiple(Dictionary<string, Type> tags)
        {
            var results = new Dictionary<string, object>();
            foreach (var tag in tags)
            {
                try
                {
                    // 复用现有的单个读取逻辑
                    results[tag.Key] = Read(tag.Key, tag.Value);
                }
                catch
                {
                    results[tag.Key] = null;
                }
            }
            return results;
        }
        public void Subscribe(string tagPath, Type dataType, int rate, Action<TagValueEventArgs> cb)
        {
            EnsureConnected();

            lock (_lockObject)
            {
                if (_subscriptions.ContainsKey(tagPath))
                {
                    Log($"标签 '{tagPath}' 已经被订阅");
                    return;
                }

                object lastValue = null;
                _lastValues[tagPath] = null;

                var timer = new Timer(_ =>
                {
                    try
                    {
                        object currentValue = Read(tagPath, dataType);

                        if (!Equals(currentValue, lastValue))
                        {
                            lastValue = currentValue;
                            _lastValues[tagPath] = currentValue;

                            cb?.Invoke(new TagValueEventArgs
                            {
                                TagName = tagPath,
                                Value = currentValue,
                                Timestamp = DateTime.Now,
                                Quality = "Good"
                            });
                        }
                    }
                    catch (Exception ex)
                    {
                        cb?.Invoke(new TagValueEventArgs
                        {
                            TagName = tagPath,
                            Value = null,
                            Timestamp = DateTime.Now,
                            Quality = $"Bad: {ex.Message}"
                        });

                        Log($"订阅轮询错误 [{tagPath}]: {ex.Message}");
                    }
                }, null, 0, rate);

                _subscriptions[tagPath] = timer;
                Log($"已订阅标签: {tagPath} (更新间隔: {rate}ms)");
            }
        }

        public void Unsubscribe(string tagPath)
        {
            lock (_lockObject)
            {
                if (_subscriptions.TryGetValue(tagPath, out var timer))
                {
                    timer?.Dispose();
                    _subscriptions.Remove(tagPath);
                    _lastValues.Remove(tagPath);
                    Log($"已取消订阅标签: {tagPath}");
                }
            }
        }

        public BrowseResult[] Browse(string parentPath = null)
        {
            throw new NotSupportedException("LibPlcTag协议不支持浏览功能");
        }

        private Tag<M, V> GetOrCreateTag<M, V>(string name) where M : IPlcMapper<V>, new() where V : struct
        {
            string key = $"{name}_{typeof(V).Name}";

            lock (_lockObject)
            {
                if (_tagCache.TryGetValue(key, out var cached))
                {
                    return (Tag<M, V>)cached;
                }

                var tag = new Tag<M, V>
                {
                    Gateway = _gateway,
                    Path = _path,
                    PlcType = _plcType,
                    Protocol = _protocol,
                    Name = name,
                    Timeout = TimeSpan.FromMilliseconds(_timeout)
                };

                try
                {
                    tag.Initialize();
                    _tagCache[key] = tag;
                    Log($"已创建Tag: {name} (类型: {typeof(V).Name})");
                    return tag;
                }
                catch (Exception ex)
                {
                    tag?.Dispose();
                    throw new InvalidOperationException($"初始化Tag '{name}' 失败: {ex.Message}", ex);
                }
            }
        }

        private void EnsureConnected()
        {
            if (!_isConnected)
                throw new InvalidOperationException("未连接到PLC设备");
        }

        private void Log(string message)
        {
            LogMessage?.Invoke(this, message);
        }

        public void Dispose()
        {
            Disconnect();
        }
    }
}