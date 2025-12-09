using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpcPlcConnector.Models;
using OpcPlcConnector.Services;

namespace OpcPlcConnector.ViewModels
{
    /// <summary>
    /// 采集控制台视图模型
    /// 功能：管理数据采集任务，实时监控采集状态
    /// </summary>
    public partial class DataCollectionViewModel : ObservableObject
    {
        #region 私有字段

        private readonly PlcCommunicationManager _plcManager;
        private readonly DataCollectionService _collectionService;
        private readonly DatabaseManager _dbManager;
        private readonly IDialogService _dialogService;
        private readonly DispatcherTimer _statisticsTimer;
        private const int MaxLogCount = 100;

        #endregion

        #region 可观察属性

        /// <summary>
        /// 是否已连接
        /// </summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(StartCollectionCommand))]
        [NotifyCanExecuteChangedFor(nameof(StopCollectionCommand))]
        private bool _isConnected;

        /// <summary>
        /// 是否正在采集
        /// </summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(StartCollectionCommand))]
        [NotifyCanExecuteChangedFor(nameof(StopCollectionCommand))]
        private bool _isCollecting;

        /// <summary>
        /// 连接信息显示
        /// </summary>
        [ObservableProperty]
        private string _connectionInfo = "未连接";

        /// <summary>
        /// 当前通讯模式
        /// </summary>
        [ObservableProperty]
        private CommunicationMode _currentMode;

        /// <summary>
        /// 读取总次数
        /// </summary>
        [ObservableProperty]
        private long _totalReadCount;

        /// <summary>
        /// 错误次数
        /// </summary>
        [ObservableProperty]
        private long _errorCount;

        /// <summary>
        /// 报警次数
        /// </summary>
        [ObservableProperty]
        private long _alarmCount;

        /// <summary>
        /// 选中的标签数量
        /// </summary>
        [ObservableProperty]
        private int _selectedTagCount;

        /// <summary>
        /// 标签总数
        /// </summary>
        [ObservableProperty]
        private int _totalTagCount;

        #endregion

        #region 集合属性

        /// <summary>
        /// 可选择的标签列表
        /// </summary>
        public ObservableCollection<SelectableTag> Tags { get; } = new();

        /// <summary>
        /// 实时数据列表
        /// </summary>
        public ObservableCollection<RealTimeDataItem> RealTimeData { get; } = new();

        /// <summary>
        /// 运行日志
        /// </summary>
        public ObservableCollection<string> Logs { get; } = new();

        #endregion

        #region 构造函数

        public DataCollectionViewModel(
            PlcCommunicationManager plcManager,
            DataCollectionService collectionService,
            DatabaseManager dbManager,
            IDialogService dialogService)
        {
            _plcManager = plcManager ?? throw new ArgumentNullException(nameof(plcManager));
            _collectionService = collectionService ?? throw new ArgumentNullException(nameof(collectionService));
            _dbManager = dbManager ?? throw new ArgumentNullException(nameof(dbManager));
            _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));

            System.Diagnostics.Debug.WriteLine("🏗️ DataCollectionViewModel 构造函数开始");

            // 订阅事件
            _plcManager.ConnectionStateChanged += OnConnectionStateChanged;
            _collectionService.CollectionStateChanged += OnCollectionStateChanged;
            _collectionService.DataCollected += OnDataCollected;
            _collectionService.LogMessage += OnLogMessage;
            _collectionService.AlarmTriggered += OnAlarmTriggered;

            // 初始化统计定时器（每秒更新一次）
            _statisticsTimer = new DispatcherTimer
            {
                Interval = TimeSpan.FromSeconds(1)
            };
            _statisticsTimer.Tick += OnStatisticsTimerTick;

            // 初始化状态
            RefreshConnectionStatus();
            LoadTags();

            AddLog("📋 采集控制台已初始化");
            System.Diagnostics.Debug.WriteLine("✅ DataCollectionViewModel 初始化完成");
        }

        #endregion

        #region 命令

        /// <summary>
        /// 启动采集
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanStartCollection))]
        private void StartCollection()
        {
            try
            {
                var selectedTags = Tags.Where(t => t.IsSelected).ToList();
                if (selectedTags.Count == 0)
                {
                    _dialogService.ShowMessage("请至少选择一个标签进行采集", "提示");
                    return;
                }

                AddLog($"🚀 准备启动采集，已选择 {selectedTags.Count} 个标签...");

                // 清空实时数据
                RealTimeData.Clear();

                // 根据当前模式初始化实时数据项
                foreach (var tag in selectedTags)
                {
                    RealTimeData.Add(new RealTimeDataItem
                    {
                        TagId = tag.TagId,
                        TagName = tag.TagName,
                        TagPath = tag.TagPath,
                        Unit = tag.Unit,
                        Value = "--",
                        Quality = "等待",
                        Timestamp = DateTime.Now
                    });
                }

                int count = 0;

                // 根据当前通讯模式启动采集
                switch (_plcManager.CurrentMode)
                {
                    case CommunicationMode.OPC_DA:
                        var opcDaTags = ConvertToOpcDaTags(selectedTags);
                        count = _collectionService.StartOpcDaCollection(opcDaTags);
                        break;

                    case CommunicationMode.OPC_UA:
                        var opcUaTags = ConvertToOpcDaTags(selectedTags);
                        count = _collectionService.StartOpcDaCollection(opcUaTags);
                        break;

                    case CommunicationMode.LibPlcTag:
                        var libPlcTags = ConvertToLibPlcTags(selectedTags);
                        count = _collectionService.StartLibPlcTagCollection(libPlcTags);
                        break;
                }

                if (count > 0)
                {
                    AddLog($"✅ 采集已启动，共 {count} 个标签");
                    _statisticsTimer.Start();
                }
                else
                {
                    AddLog("❌ 采集启动失败，请检查连接状态");
                }
            }
            catch (Exception ex)
            {
                AddLog($"❌ 启动采集异常: {ex.Message}");
                _dialogService.ShowMessage($"启动采集失败: {ex.Message}", "错误");
            }
        }

        private bool CanStartCollection() => IsConnected && !IsCollecting;

        /// <summary>
        /// 停止采集
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanStopCollection))]
        private void StopCollection()
        {
            try
            {
                _collectionService.Stop();
                _statisticsTimer.Stop();
                AddLog("⏹️ 采集已停止");
            }
            catch (Exception ex)
            {
                AddLog($"❌ 停止采集异常: {ex.Message}");
            }
        }

        private bool CanStopCollection() => IsCollecting;

        /// <summary>
        /// 全选标签
        /// </summary>
        [RelayCommand]
        private void SelectAll()
        {
            foreach (var tag in Tags)
            {
                tag.IsSelected = true;
            }
            UpdateSelectedTagCount();
            AddLog($"✅ 已全选 {Tags.Count} 个标签");
        }

        /// <summary>
        /// 全不选标签
        /// </summary>
        [RelayCommand]
        private void SelectNone()
        {
            foreach (var tag in Tags)
            {
                tag.IsSelected = false;
            }
            UpdateSelectedTagCount();
            AddLog("✅ 已取消全部选择");
        }

        /// <summary>
        /// 刷新标签列表
        /// </summary>
        [RelayCommand]
        private void RefreshTags()
        {
            LoadTags();
            AddLog("🔄 标签列表已刷新");
        }

        /// <summary>
        /// 清空日志
        /// </summary>
        [RelayCommand]
        private void ClearLogs()
        {
            Logs.Clear();
            AddLog("🗑️ 日志已清空");
        }

        #endregion

        #region 私有方法

        /// <summary>
        /// 刷新连接状态
        /// </summary>
        private void RefreshConnectionStatus()
        {
            IsConnected = _plcManager.IsConnected;
            CurrentMode = _plcManager.CurrentMode;
            IsCollecting = _collectionService.IsRunning;

            if (IsConnected)
            {
                string modeName = CurrentMode switch
                {
                    CommunicationMode.OPC_DA => "OPC DA",
                    CommunicationMode.OPC_UA => "OPC UA",
                    CommunicationMode.LibPlcTag => "EtherNet/IP",
                    _ => "未知"
                };
                ConnectionInfo = $"已连接 ({modeName})";
            }
            else
            {
                ConnectionInfo = "未连接";
            }
        }

        /// <summary>
        /// 加载标签列表
        /// </summary>
        private void LoadTags()
        {
            Tags.Clear();
            RealTimeData.Clear();

            if (!IsConnected)
            {
                AddLog("⚠️ 未连接设备，无法加载标签");
                TotalTagCount = 0;
                SelectedTagCount = 0;
                return;
            }

            try
            {
                switch (_plcManager.CurrentMode)
                {
                    case CommunicationMode.OPC_DA:
                    case CommunicationMode.OPC_UA:
                        LoadOpcTags();
                        break;

                    case CommunicationMode.LibPlcTag:
                        LoadLibPlcTags();
                        break;
                }

                TotalTagCount = Tags.Count;
                UpdateSelectedTagCount();
                AddLog($"📋 已加载 {Tags.Count} 个标签");
            }
            catch (Exception ex)
            {
                AddLog($"❌ 加载标签失败: {ex.Message}");
                System.Diagnostics.Debug.WriteLine($"❌ 加载标签异常: {ex}");
            }
        }

        /// <summary>
        /// 加载 OPC DA/UA 标签
        /// </summary>
        private void LoadOpcTags()
        {
            var tagConfigs = _dbManager.GetAllTagConfigurations();
            foreach (var tag in tagConfigs)
            {
                var selectableTag = new SelectableTag
                {
                    IsSelected = tag.IsMonitored,
                    TagId = tag.TagId,
                    DeviceId = tag.DeviceId,
                    TagName = tag.TagName ?? tag.TagPath,
                    TagPath = tag.TagPath,
                    DataType = tag.DataType,
                    Unit = tag.Unit ?? "",
                    SamplingInterval = tag.SamplingInterval
                };
                selectableTag.PropertyChanged += OnTagSelectionChanged;
                Tags.Add(selectableTag);
            }
        }

        /// <summary>
        /// 加载 LibPlcTag 标签
        /// </summary>
        private void LoadLibPlcTags()
        {
            var tagConfigs = _dbManager.GetAllLibPlcTagConfigurations();
            foreach (var tag in tagConfigs)
            {
                var selectableTag = new SelectableTag
                {
                    IsSelected = tag.IsMonitored,
                    TagId = tag.TagId,
                    DeviceId = tag.DeviceId,
                    TagName = tag.TagName ?? tag.TagPath,
                    TagPath = tag.TagPath,
                    DataType = tag.DataType.ToString(),
                    Unit = tag.Unit ?? "",
                    SamplingInterval = tag.SamplingInterval
                };
                selectableTag.PropertyChanged += OnTagSelectionChanged;
                Tags.Add(selectableTag);
            }
        }

        /// <summary>
        /// 标签选择变化时更新计数
        /// </summary>
        private void OnTagSelectionChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(SelectableTag.IsSelected))
            {
                UpdateSelectedTagCount();
            }
        }

        /// <summary>
        /// 转换为 OPC DA 标签配置
        /// </summary>
        private List<TagConfiguration> ConvertToOpcDaTags(List<SelectableTag> selectedTags)
        {
            var allTags = _dbManager.GetAllTagConfigurations();
            return allTags.Where(t => selectedTags.Any(s => s.TagId == t.TagId)).ToList();
        }

        /// <summary>
        /// 转换为 LibPlcTag 标签配置
        /// </summary>
        private List<LibPlcTagConfiguration> ConvertToLibPlcTags(List<SelectableTag> selectedTags)
        {
            var allTags = _dbManager.GetAllLibPlcTagConfigurations();
            return allTags.Where(t => selectedTags.Any(s => s.TagId == t.TagId)).ToList();
        }

        /// <summary>
        /// 更新选中标签数量
        /// </summary>
        private void UpdateSelectedTagCount()
        {
            SelectedTagCount = Tags.Count(t => t.IsSelected);
        }

        /// <summary>
        /// 添加日志
        /// </summary>
        private void AddLog(string message)
        {
            Application.Current?.Dispatcher.Invoke(() =>
            {
                string logEntry = $"[{DateTime.Now:HH:mm:ss}] {message}";
                Logs.Add(logEntry);

                // 保持日志数量在限制内
                while (Logs.Count > MaxLogCount)
                {
                    Logs.RemoveAt(0);
                }
            });
        }

        #endregion

        #region 事件处理

        /// <summary>
        /// 连接状态变化
        /// </summary>
        private void OnConnectionStateChanged(object sender, bool isConnected)
        {
            Application.Current?.Dispatcher.Invoke(() =>
            {
                RefreshConnectionStatus();
                if (isConnected)
                {
                    LoadTags();
                    AddLog("🔌 设备已连接");
                }
                else
                {
                    Tags.Clear();
                    RealTimeData.Clear();
                    TotalTagCount = 0;
                    SelectedTagCount = 0;
                    AddLog("🔌 设备已断开");
                }
            });
        }

        /// <summary>
        /// 采集状态变化
        /// </summary>
        private void OnCollectionStateChanged(object sender, bool isCollecting)
        {
            Application.Current?.Dispatcher.Invoke(() =>
            {
                IsCollecting = isCollecting;
                StartCollectionCommand.NotifyCanExecuteChanged();
                StopCollectionCommand.NotifyCanExecuteChanged();
            });
        }

        /// <summary>
        /// 数据采集回调
        /// </summary>
        private void OnDataCollected(object sender, DataCollectedEventArgs e)
        {
            Application.Current?.Dispatcher.Invoke(() =>
            {
                // 查找对应的实时数据项并更新
                var dataItem = RealTimeData.FirstOrDefault(d => d.TagId == e.TagId);
                if (dataItem != null)
                {
                    dataItem.Value = e.Value.ToString("F2");
                    dataItem.Quality = e.Quality.ToString();
                    dataItem.Timestamp = e.Timestamp;
                    dataItem.IsAlarm = e.IsAlarm;
                }
            });
        }

        /// <summary>
        /// 日志消息回调
        /// </summary>
        private void OnLogMessage(object sender, string message)
        {
            AddLog(message);
        }

        /// <summary>
        /// 报警触发回调
        /// </summary>
        private void OnAlarmTriggered(object sender, AlarmRecord alarm)
        {
            AddLog($"⚠️ 报警: {alarm.Message}");
        }

        /// <summary>
        /// 统计定时器回调
        /// </summary>
        private void OnStatisticsTimerTick(object sender, EventArgs e)
        {
            TotalReadCount = _collectionService.TotalReadCount;
            ErrorCount = _collectionService.ErrorCount;
            AlarmCount = _collectionService.AlarmCount;
        }

        #endregion

        #region 清理资源

        /// <summary>
        /// 清理资源
        /// </summary>
        public void Cleanup()
        {
            _statisticsTimer?.Stop();

            // 取消标签选择事件订阅
            foreach (var tag in Tags)
            {
                tag.PropertyChanged -= OnTagSelectionChanged;
            }

            _plcManager.ConnectionStateChanged -= OnConnectionStateChanged;
            _collectionService.CollectionStateChanged -= OnCollectionStateChanged;
            _collectionService.DataCollected -= OnDataCollected;
            _collectionService.LogMessage -= OnLogMessage;
            _collectionService.AlarmTriggered -= OnAlarmTriggered;

            System.Diagnostics.Debug.WriteLine("🧹 DataCollectionViewModel 资源已清理");
        }

        #endregion
    }

    #region 辅助模型类

    /// <summary>
    /// 可选择的标签（用于采集控制台）
    /// </summary>
    public class SelectableTag : INotifyPropertyChanged
    {
        private bool _isSelected;
        private string _tagName;
        private string _tagPath;
        private string _dataType;
        private string _unit;
        private int _samplingInterval;
        private int _tagId;
        private int _deviceId;

        public bool IsSelected
        {
            get => _isSelected;
            set { _isSelected = value; OnPropertyChanged(); }
        }

        public int TagId
        {
            get => _tagId;
            set { _tagId = value; OnPropertyChanged(); }
        }

        public int DeviceId
        {
            get => _deviceId;
            set { _deviceId = value; OnPropertyChanged(); }
        }

        public string TagName
        {
            get => _tagName;
            set { _tagName = value; OnPropertyChanged(); }
        }

        public string TagPath
        {
            get => _tagPath;
            set { _tagPath = value; OnPropertyChanged(); }
        }

        public string DataType
        {
            get => _dataType;
            set { _dataType = value; OnPropertyChanged(); }
        }

        public string Unit
        {
            get => _unit;
            set { _unit = value; OnPropertyChanged(); }
        }

        public int SamplingInterval
        {
            get => _samplingInterval;
            set { _samplingInterval = value; OnPropertyChanged(); }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    /// <summary>
    /// 实时数据项（用于采集控制台显示）
    /// </summary>
    public class RealTimeDataItem : INotifyPropertyChanged
    {
        private int _tagId;
        private string _tagName;
        private string _tagPath;
        private string _value;
        private string _quality;
        private DateTime _timestamp;
        private string _unit;
        private bool _isAlarm;

        public int TagId
        {
            get => _tagId;
            set { _tagId = value; OnPropertyChanged(); }
        }

        public string TagName
        {
            get => _tagName;
            set { _tagName = value; OnPropertyChanged(); }
        }

        public string TagPath
        {
            get => _tagPath;
            set { _tagPath = value; OnPropertyChanged(); }
        }

        public string Value
        {
            get => _value;
            set { _value = value; OnPropertyChanged(); OnPropertyChanged(nameof(ValueWithUnit)); }
        }

        public string Quality
        {
            get => _quality;
            set { _quality = value; OnPropertyChanged(); }
        }

        public DateTime Timestamp
        {
            get => _timestamp;
            set { _timestamp = value; OnPropertyChanged(); OnPropertyChanged(nameof(TimestampDisplay)); }
        }

        public string Unit
        {
            get => _unit;
            set { _unit = value; OnPropertyChanged(); OnPropertyChanged(nameof(ValueWithUnit)); }
        }

        public bool IsAlarm
        {
            get => _isAlarm;
            set { _isAlarm = value; OnPropertyChanged(); }
        }

        /// <summary>
        /// 格式化的时间戳
        /// </summary>
        public string TimestampDisplay => Timestamp.ToString("HH:mm:ss");

        /// <summary>
        /// 带单位的值显示
        /// </summary>
        public string ValueWithUnit => string.IsNullOrEmpty(Unit) ? Value : $"{Value} {Unit}";

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    #endregion
}