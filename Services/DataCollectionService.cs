using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using OpcPlcConnector.Models;

namespace OpcPlcConnector.Services
{
    /// <summary>
    /// 数据采集服务 - 优化版
    /// OPC DA: 采用批量读取 (Batch Read)
    /// LibPlcTag: 采用 Task 循环 (Task Loop)
    /// </summary>
    public class DataCollectionService : IDisposable
    {
        #region 私有字段

        private readonly PlcCommunicationManager _plc;
        private readonly DatabaseManager _db;
        private readonly object _lockObject = new object();

        // 使用 CancellationTokenSource 管理后台采集任务
        private List<CancellationTokenSource> _runningTasks = new List<CancellationTokenSource>();

        // 采集统计
        private long _totalReadCount;
        private long _errorCount;
        private long _alarmCount;

        private bool _isRunning;
        private bool _disposed;

        // 当前采集的通信模式
        private CommunicationMode _currentCollectionMode;

        #endregion

        #region 事件

        public event EventHandler<string> LogMessage;
        public event EventHandler<AlarmRecord> AlarmTriggered;
        public event EventHandler<DataCollectedEventArgs> DataCollected;

        /// <summary>
        /// 采集状态变化事件
        /// </summary>
        public event EventHandler<bool> CollectionStateChanged;

        #endregion

        #region 公共属性

        public bool IsRunning => _isRunning;
        public CommunicationMode CurrentCollectionMode => _currentCollectionMode;

        // 返回当前运行的采集线程数
        public int ActiveTaskCount => _runningTasks.Count;

        public long TotalReadCount => Interlocked.Read(ref _totalReadCount);
        public long ErrorCount => Interlocked.Read(ref _errorCount);
        public long AlarmCount => Interlocked.Read(ref _alarmCount);

        #endregion

        #region 构造函数

        public DataCollectionService(PlcCommunicationManager plc, DatabaseManager db)
        {
            _plc = plc ?? throw new ArgumentNullException(nameof(plc));
            _db = db ?? throw new ArgumentNullException(nameof(db));
        }

        #endregion

        #region 启动/停止方法

        /// <summary>
        /// 启动 OPC DA 采集 (方案二：批量读取)
        /// </summary>
        public int StartOpcDaCollection(List<TagConfiguration> tags)
        {
            if (tags == null || tags.Count == 0)
            {
                Log("没有 OPC DA 标签需要采集");
                return 0;
            }

            if (_plc.CurrentMode != CommunicationMode.OPC_DA || !_plc.IsConnected)
            {
                Log("错误：未连接或模式不匹配，无法启动 OPC DA 采集");
                return 0;
            }

            lock (_lockObject)
            {
                StopInternal(); // 停止旧任务
                _isRunning = true;
                _currentCollectionMode = CommunicationMode.OPC_DA;
                CollectionStateChanged?.Invoke(this, true);
                // 1. 按采样间隔分组 (例如: 1000ms的一组, 500ms的一组)
                var groupedTags = tags.Where(t => t.IsMonitored)
                                      .GroupBy(t => t.SamplingInterval);

                int taskCount = 0;
                int tagCount = 0;

                foreach (var group in groupedTags)
                {
                    var cts = new CancellationTokenSource();
                    _runningTasks.Add(cts);

                    int interval = group.Key;
                    var tagList = group.ToList();
                    tagCount += tagList.Count;

                    // 2. 为每组频率启动一个批量采集任务
                    Task.Factory.StartNew(() => RunOpcBatchLoop(interval, tagList, cts.Token),
                        cts.Token,
                        TaskCreationOptions.LongRunning,
                        TaskScheduler.Default);

                    taskCount++;
                }

                if (tagCount > 0)
                {
                    Log($"OPC DA 批量采集已启动: {tagCount} 个标签, {taskCount} 个采集线程");
                }
                return tagCount;
            }
        }

        /// <summary>
        /// 启动 LibPlcTag 采集 (方案一：Task 循环)
        /// </summary>
        public int StartLibPlcTagCollection(List<LibPlcTagConfiguration> tags)
        {
            if (tags == null || tags.Count == 0)
            {
                Log("没有 LibPlcTag 标签需要采集");
                return 0;
            }

            if (_plc.CurrentMode != CommunicationMode.LibPlcTag || !_plc.IsConnected)
            {
                Log("错误：未连接或模式不匹配，无法启动 LibPlcTag 采集");
                return 0;
            }

            lock (_lockObject)
            {
                StopInternal();
                _isRunning = true;
                _currentCollectionMode = CommunicationMode.LibPlcTag;
                CollectionStateChanged?.Invoke(this, true);

                // 1. 按采样间隔分组
                var groupedTags = tags.Where(t => t.IsMonitored)
                                      .GroupBy(t => t.SamplingInterval);

                int taskCount = 0;
                int tagCount = 0;

                foreach (var group in groupedTags)
                {
                    var cts = new CancellationTokenSource();
                    _runningTasks.Add(cts);

                    int interval = group.Key;
                    var tagList = group.ToList();
                    tagCount += tagList.Count;

                    // 2. 为每组频率启动一个循环采集任务
                    Task.Factory.StartNew(() => RunLibPlcLoop(interval, tagList, cts.Token),
                        cts.Token,
                        TaskCreationOptions.LongRunning,
                        TaskScheduler.Default);

                    taskCount++;
                }

                if (tagCount > 0)
                {
                    Log($"LibPlcTag 循环采集已启动: {tagCount} 个标签, {taskCount} 个采集线程");
                }
                return tagCount;
            }
        }

        public int StartByCurrentMode(List<TagConfiguration> opcTags, List<LibPlcTagConfiguration> libPlcTags)
        {
            if (_plc.CurrentMode == CommunicationMode.OPC_DA)
                return StartOpcDaCollection(opcTags);
            else if (_plc.CurrentMode == CommunicationMode.OPC_UA)
                return StartOpcUaCollection(opcTags);
            else
                return StartLibPlcTagCollection(libPlcTags);
        }

        public void Stop()
        {
            lock (_lockObject)
            {
                StopInternal();
                Log("采集服务已停止");
            }
        }

        private void StopInternal()
        {
            _isRunning = false;
            CollectionStateChanged?.Invoke(this, false);
            foreach (var cts in _runningTasks)
            {
                try { cts.Cancel(); cts.Dispose(); } catch { }
            }
            _runningTasks.Clear();
        }

        #endregion

        #region OPC DA 批量采集循环 (核心优化)

        private async Task RunOpcBatchLoop(int interval, List<TagConfiguration> tags, CancellationToken token)
        {
            // 预先缓存类型，避免循环中重复解析
            var typeMap = tags.ToDictionary(t => t.TagPath, t => GetDotNetType(t.DataType));

            while (!token.IsCancellationRequested)
            {
                var startTime = DateTime.Now;

                try
                {
                    // 1. 执行批量读取 (一次网络交互读取所有数据)
                    // 注意：需确保 PlcCommunicationManager 有 ReadMultiple 方法
                    var results = _plc.ReadMultiple(typeMap);

                    // 2. 处理结果
                    foreach (var tag in tags)
                    {
                        // 检查结果字典中是否有该标签的数据
                        if (results.TryGetValue(tag.TagPath, out object val) && val != null)
                        {
                            try
                            {
                                double numVal = Convert.ToDouble(val);
                                Interlocked.Increment(ref _totalReadCount);

                                // 存入数据库
                                _db.InsertHistoricalData(tag.TagId, numVal, DataQuality.Good);

                                // 触发事件
                                OnDataCollected(tag.TagId, tag.TagName, numVal, DataQuality.Good, CommunicationMode.OPC_DA);

                                // 检查报警
                                CheckOpcDaAlarm(tag, numVal);
                            }
                            catch
                            {
                                // 转换失败等单一标签错误不应中断整个循环
                                Interlocked.Increment(ref _errorCount);
                            }
                        }
                        else
                        {
                            // 读取返回 null 或 key 不存在
                            Interlocked.Increment(ref _errorCount);
                            // 可选：记录 Bad Quality 数据
                        }
                    }
                }
                catch (Exception ex)
                {
                    Interlocked.Increment(ref _errorCount);
                    Log($"OPC 批量采集周期异常: {ex.Message}");
                }

                // 3. 智能延时：扣除执行时间，保持频率稳定
                var elapsed = (DateTime.Now - startTime).TotalMilliseconds;
                var delay = interval - (int)elapsed;

                if (delay > 0)
                {
                    try { await Task.Delay(delay, token); } catch (OperationCanceledException) { break; }
                }
            }
        }

        #endregion
        /// <summary>
        /// 启动 OPC UA 采集（使用订阅机制）
        /// </summary>
        public int StartOpcUaCollection(List<TagConfiguration> tags)
        {
            if (tags == null || tags.Count == 0)
            {
                Log("没有 OPC UA 标签需要采集");
                return 0;
            }

            if (_plc.CurrentMode != CommunicationMode.OPC_UA || !_plc.IsConnected)
            {
                Log("错误：未连接或模式不匹配，无法启动 OPC UA 采集");
                return 0;
            }

            lock (_lockObject)
            {
                StopInternal();
                _isRunning = true;
                _currentCollectionMode = CommunicationMode.OPC_UA;

                int tagCount = 0;

                foreach (var tag in tags.Where(t => t.IsMonitored))
                {
                    try
                    {
                        Type type = GetDotNetType(tag.DataType);

                        _plc.Subscribe(tag.TagPath, type, tag.SamplingInterval, (args) =>
                        {
                            try
                            {
                                if (args.Value != null)
                                {
                                    double numVal = Convert.ToDouble(args.Value);
                                    Interlocked.Increment(ref _totalReadCount);

                                    _db.InsertHistoricalData(tag.TagId, numVal, DataQuality.Good);
                                    OnDataCollected(tag.TagId, tag.TagName, numVal, DataQuality.Good, CommunicationMode.OPC_UA);
                                    CheckOpcDaAlarm(tag, numVal); // 复用 OPC DA 的报警检查逻辑
                                }
                            }
                            catch (Exception ex)
                            {
                                Interlocked.Increment(ref _errorCount);
                                Log($"OPC UA 数据处理异常 [{tag.TagName}]: {ex.Message}");
                            }
                        });

                        tagCount++;
                    }
                    catch (Exception ex)
                    {
                        Log($"订阅标签失败 [{tag.TagName}]: {ex.Message}");
                    }
                }

                if (tagCount > 0)
                {
                    Log($"OPC UA 订阅采集已启动: {tagCount} 个标签");
                }

                return tagCount;
            }
        }

        #region LibPlcTag 循环采集 (优化掉 Timer)

        private async Task RunLibPlcLoop(int interval, List<LibPlcTagConfiguration> tags, CancellationToken token)
        {
            while (!token.IsCancellationRequested)
            {
                var startTime = DateTime.Now;

                try
                {
                    // 循环读取每个标签
                    // 这里不使用 Parallel，以防止瞬间并发过高导致 PLC 拒绝连接
                    // 如果标签非常多，可以考虑在这里分批处理
                    foreach (var tag in tags)
                    {
                        if (token.IsCancellationRequested) break;
                        ProcessSingleLibPlcTag(tag);
                    }
                }
                catch (Exception ex)
                {
                    Log($"LibPlcTag 采集循环异常: {ex.Message}");
                }

                // 智能延时
                var elapsed = (DateTime.Now - startTime).TotalMilliseconds;
                var delay = interval - (int)elapsed;

                if (delay > 0)
                {
                    try { await Task.Delay(delay, token); } catch (OperationCanceledException) { break; }
                }
            }
        }

        private void ProcessSingleLibPlcTag(LibPlcTagConfiguration tag)
        {
            try
            {
                Type type = tag.GetDotNetType();
                string fullPath = tag.GetFullPath();

                object val = _plc.Read(fullPath, type);

                // 确保值不为空
                if (val == null) throw new Exception("读取返回空值");

                double numVal = Convert.ToDouble(val);

                Interlocked.Increment(ref _totalReadCount);

                // 数据库和事件
                _db.InsertLibPlcTagHistoricalData(tag.TagId, numVal, DataQuality.Good);
                OnDataCollected(tag.TagId, tag.TagName, numVal, DataQuality.Good, CommunicationMode.LibPlcTag);

                // 报警
                CheckLibPlcTagAlarm(tag, numVal);
            }
            catch
            {
                Interlocked.Increment(ref _errorCount);
                // 可选：_db.InsertLibPlcTagHistoricalData(tag.TagId, 0, DataQuality.Bad);
            }
        }

        #endregion

        #region 报警处理逻辑

        private void CheckOpcDaAlarm(TagConfiguration tag, double val)
        {
            AlarmLevel? level = null;
            double threshold = 0;

            if (val > tag.CriticalMax) { level = AlarmLevel.Critical; threshold = tag.CriticalMax; }
            else if (val < tag.CriticalMin) { level = AlarmLevel.Critical; threshold = tag.CriticalMin; }
            else if (tag.WarningMax > 0 && val > tag.WarningMax) { level = AlarmLevel.Warning; threshold = tag.WarningMax; }
            else if (tag.WarningMin > 0 && val < tag.WarningMin) { level = AlarmLevel.Warning; threshold = tag.WarningMin; }

            if (level.HasValue)
            {
                CreateAndRecordAlarm(tag.TagId, tag.DeviceId, tag.TagName, val, threshold, level.Value, CommunicationMode.OPC_DA);
            }
        }

        private void CheckLibPlcTagAlarm(LibPlcTagConfiguration tag, double val)
        {
            AlarmLevel level = tag.GetAlarmLevel(val);
            if (level != AlarmLevel.None)
            {
                double threshold = level == AlarmLevel.Critical
                    ? (val > tag.CriticalMax ? tag.CriticalMax : tag.CriticalMin)
                    : (val > tag.WarningMax ? tag.WarningMax : tag.WarningMin);

                CreateAndRecordAlarm(tag.TagId, tag.DeviceId, tag.TagName, val, threshold, level, CommunicationMode.LibPlcTag);
            }
        }

        private void CreateAndRecordAlarm(int tagId, int deviceId, string tagName, double value, double threshold, AlarmLevel level, CommunicationMode mode)
        {
            string modePrefix = mode == CommunicationMode.LibPlcTag ? "[LibPlcTag] " : "[OPC DA] ";

            // 简单的防抖动机制：实际项目中应该检查该 Tag 是否已经处于活动报警状态
            // 这里为了简化，我们只记录 Log 和 Event

            var alarm = new AlarmRecord
            {
                TagId = tagId,
                DeviceId = deviceId,
                AlarmLevel = level,
                AlarmType = AlarmType.Threshold,
                Message = $"{modePrefix}{tagName} 值 {value:F2} 超出{level}范围 (阈值:{threshold})",
                Value = value,
                Threshold = threshold,
                OccurredAt = DateTime.Now,
                Status = AlarmStatus.Active
            };

            try
            {
                // 注意：高频报警可能会写爆数据库，建议加缓存层
                _db.InsertAlarm(alarm);
                Interlocked.Increment(ref _alarmCount);
                AlarmTriggered?.Invoke(this, alarm);
                Log($"🚨 {alarm.Message}");
            }
            catch (Exception ex)
            {
                Log($"记录报警失败: {ex.Message}");
            }
        }

        #endregion

        #region 辅助方法

        private Type GetDotNetType(string dataType)
        {
            if (string.IsNullOrEmpty(dataType)) return typeof(int);
            return dataType.ToLower() switch
            {
                "float" or "real" or "single" => typeof(float),
                "double" or "lreal" => typeof(double),
                "bool" or "boolean" => typeof(bool),
                "short" or "int16" or "int" => typeof(short),
                "int32" or "dint" => typeof(int),
                "long" or "int64" or "lint" => typeof(long),
                "byte" or "uint8" => typeof(byte),
                "string" => typeof(string),
                _ => typeof(int)
            };
        }

        private void OnDataCollected(int tagId, string tagName, double value, DataQuality quality, CommunicationMode mode)
        {
            DataCollected?.Invoke(this, new DataCollectedEventArgs
            {
                TagId = tagId,
                TagName = tagName,
                Value = value,
                Quality = quality,
                Timestamp = DateTime.Now,
                CommunicationMode = mode
            });
        }

        private void Log(string msg) => LogMessage?.Invoke(this, msg);

        public void ResetStatistics()
        {
            Interlocked.Exchange(ref _totalReadCount, 0);
            Interlocked.Exchange(ref _errorCount, 0);
            Interlocked.Exchange(ref _alarmCount, 0);
            Log("统计计数器已重置");
        }

        public string GetStatusSummary()
        {
            string modeStr = _currentCollectionMode == CommunicationMode.OPC_DA ? "OPC DA" : "LibPlcTag";
            return $"状态: {(_isRunning ? "运行中" : "已停止")}, 模式: {modeStr}, 线程数: {ActiveTaskCount}, 总采集: {TotalReadCount}, 错误: {ErrorCount}, 报警: {AlarmCount}";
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
                Stop();
            }
            _disposed = true;
        }
        // ... DataCollectionService 类的代码结束 ...

        #region 事件参数类

        /// <summary>
        /// 数据采集事件参数
        /// </summary>


        #endregion
    }
    public class DataCollectedEventArgs : EventArgs
    {
        /// <summary>
        /// 标签ID
        /// </summary>
        public int TagId { get; set; }

        /// <summary>
        /// 标签名称
        /// </summary>
        public string TagName { get; set; }

        /// <summary>
        /// 采集值
        /// </summary>
        public double Value { get; set; }

        /// <summary>
        /// 数据质量
        /// </summary>
        public DataQuality Quality { get; set; }

        /// <summary>
        /// 时间戳
        /// </summary>
        public DateTime Timestamp { get; set; }

        /// <summary>
        /// 通信模式
        /// </summary>
        public CommunicationMode CommunicationMode { get; set; }

        /// <summary>
        /// 是否处于报警状态
        /// </summary>
        public bool IsAlarm { get; set; }
    }
    #endregion
}