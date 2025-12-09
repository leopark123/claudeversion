using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Runtime.CompilerServices;

namespace OpcPlcConnector.Models
{
    #region 枚举定义

    /// <summary>
    /// 设备状态
    /// </summary>
    public enum DeviceStatus
    {
        [Description("正常")] Normal,
        [Description("警告")] Warning,
        [Description("故障")] Fault,
        [Description("离线")] Offline,
        [Description("维护中")] Maintenance
    }

    /// <summary>
    /// 报警级别
    /// </summary>
    public enum AlarmLevel
    {
        [Description("无")] None,
        [Description("信息")] Info,
        [Description("警告")] Warning,
        [Description("危急")] Critical,
        [Description("紧急")] Emergency
    }

    /// <summary>
    /// 报警类型
    /// </summary>
    public enum AlarmType
    {
        [Description("阈值报警")] Threshold,
        [Description("变化率报警")] RateOfChange,
        [Description("偏差报警")] Deviation,
        [Description("状态变化")] StateChange,
        [Description("通信故障")] CommunicationFault,
        [Description("系统报警")] System
    }

    /// <summary>
    /// 报警状态
    /// </summary>
    public enum AlarmStatus
    {
        [Description("活动")] Active,
        [Description("已确认")] Acknowledged,
        [Description("已清除")] Cleared
    }

    /// <summary>
    /// 维护类型
    /// </summary>
    public enum MaintenanceType
    {
        [Description("预防性维护")] Preventive,
        [Description("纠正性维护")] Corrective,
        [Description("预测性维护")] Predictive,
        [Description("应急维修")] Emergency
    }

    /// <summary>
    /// 维护状态
    /// </summary>
    public enum MaintenanceStatus
    {
        [Description("已计划")] Scheduled,
        [Description("进行中")] InProgress,
        [Description("已完成")] Completed,
        [Description("已取消")] Cancelled
    }

    /// <summary>
    /// 健康状态
    /// </summary>
    public enum HealthStatus
    {
        [Description("优秀")] Excellent,
        [Description("良好")] Good,
        [Description("警告")] Warning,
        [Description("危急")] Critical,
        [Description("未知")] Unknown
    }

    /// <summary>
    /// 数据质量
    /// </summary>
    public enum DataQuality
    {
        [Description("良好")] Good,
        [Description("不确定")] Uncertain,
        [Description("不良")] Bad,
        [Description("未知")] Unknown
    }

    /// <summary>
    /// 趋势类型
    /// </summary>
    public enum TrendType
    {
        [Description("稳定")] Stable,
        [Description("上升")] Rising,
        [Description("下降")] Falling,
        [Description("数据不足")] InsufficientData
    }

    #endregion

    #region 设备模型

    /// <summary>
    /// 设备实体
    /// </summary>
    public class Device : INotifyPropertyChanged
    {
        private int _deviceId;
        private string _deviceName;
        private string _deviceType;
        private string _location;
        private DateTime _installDate;
        private DeviceStatus _status;
        private DateTime? _lastMaintenanceDate;

        public int DeviceId
        {
            get => _deviceId;
            set => SetProperty(ref _deviceId, value);
        }

        [Required(ErrorMessage = "设备名称不能为空")]
        [StringLength(100, MinimumLength = 1, ErrorMessage = "设备名称长度必须在1-100字符之间")]
        public string DeviceName
        {
            get => _deviceName;
            set => SetProperty(ref _deviceName, value);
        }

        [StringLength(50, ErrorMessage = "设备类型长度不能超过50字符")]
        public string DeviceType
        {
            get => _deviceType;
            set => SetProperty(ref _deviceType, value);
        }

        [StringLength(200, ErrorMessage = "位置长度不能超过200字符")]
        public string Location
        {
            get => _location;
            set => SetProperty(ref _location, value);
        }

        public DateTime InstallDate
        {
            get => _installDate;
            set => SetProperty(ref _installDate, value);
        }

        /// <summary>
        /// 设备状态（枚举类型）
        /// </summary>
        public DeviceStatus Status
        {
            get => _status;
            set => SetProperty(ref _status, value);
        }

        /// <summary>
        /// 状态字符串（用于数据库读写）
        /// </summary>
        public string StatusString
        {
            get => Status.ToString();
            set
            {
                if (Enum.TryParse<DeviceStatus>(value, true, out var status))
                    Status = status;
                else
                    Status = DeviceStatus.Normal;
            }
        }

        public DateTime? LastMaintenanceDate
        {
            get => _lastMaintenanceDate;
            set => SetProperty(ref _lastMaintenanceDate, value);
        }

        public int OperatingDays => (DateTime.Now - InstallDate).Days;

        public int? DaysSinceLastMaintenance =>
            LastMaintenanceDate.HasValue ? (int?)(DateTime.Now - LastMaintenanceDate.Value).Days : null;

        public bool NeedsMaintenance =>
            !LastMaintenanceDate.HasValue || DaysSinceLastMaintenance > 90;

        public Device()
        {
            InstallDate = DateTime.Now;
            Status = DeviceStatus.Normal;
        }

        public Device Clone()
        {
            return new Device
            {
                DeviceId = this.DeviceId,
                DeviceName = this.DeviceName,
                DeviceType = this.DeviceType,
                Location = this.Location,
                InstallDate = this.InstallDate,
                Status = this.Status,
                LastMaintenanceDate = this.LastMaintenanceDate
            };
        }

        public override string ToString() => $"{DeviceName} ({DeviceType}) - {Status}";

        #region INotifyPropertyChanged

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return false;
            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        #endregion
    }

    #endregion

    #region 标签配置模型

    /// <summary>
    /// OPC DA 标签配置
    /// </summary>
    public class TagConfiguration : INotifyPropertyChanged
    {
        private int _tagId;
        private int _deviceId;
        private string _tagPath;
        private string _tagName;
        private string _dataType;
        private string _unit;
        private double _normalMin;
        private double _normalMax;
        private double _warningMin;
        private double _warningMax;
        private double _criticalMin;
        private double _criticalMax;
        private bool _isMonitored;
        private int _samplingInterval;

        public int TagId
        {
            get => _tagId;
            set => SetProperty(ref _tagId, value);
        }

        public int DeviceId
        {
            get => _deviceId;
            set => SetProperty(ref _deviceId, value);
        }

        [Required(ErrorMessage = "标签路径不能为空")]
        public string TagPath
        {
            get => _tagPath;
            set => SetProperty(ref _tagPath, value);
        }

        public string TagName
        {
            get => _tagName;
            set => SetProperty(ref _tagName, value);
        }

        public string DataType
        {
            get => _dataType;
            set => SetProperty(ref _dataType, value);
        }

        public string Unit
        {
            get => _unit;
            set => SetProperty(ref _unit, value);
        }

        public double NormalMin
        {
            get => _normalMin;
            set => SetProperty(ref _normalMin, value);
        }

        public double NormalMax
        {
            get => _normalMax;
            set => SetProperty(ref _normalMax, value);
        }

        public double WarningMin
        {
            get => _warningMin;
            set => SetProperty(ref _warningMin, value);
        }

        public double WarningMax
        {
            get => _warningMax;
            set => SetProperty(ref _warningMax, value);
        }

        public double CriticalMin
        {
            get => _criticalMin;
            set => SetProperty(ref _criticalMin, value);
        }

        public double CriticalMax
        {
            get => _criticalMax;
            set => SetProperty(ref _criticalMax, value);
        }

        public bool IsMonitored
        {
            get => _isMonitored;
            set => SetProperty(ref _isMonitored, value);
        }

        public int SamplingInterval
        {
            get => _samplingInterval;
            set => SetProperty(ref _samplingInterval, value);
        }

        public double NormalRange => NormalMax - NormalMin;

        public bool IsInNormalRange(double value) => value >= NormalMin && value <= NormalMax;

        public bool IsInWarningRange(double value) =>
            (value < NormalMin && value >= WarningMin) || (value > NormalMax && value <= WarningMax);

        public bool IsInCriticalRange(double value) => value < CriticalMin || value > CriticalMax;

        public AlarmLevel GetAlarmLevel(double value)
        {
            if (IsInCriticalRange(value)) return AlarmLevel.Critical;
            if (IsInWarningRange(value)) return AlarmLevel.Warning;
            return AlarmLevel.Info;
        }

        public TagConfiguration()
        {
            IsMonitored = true;
            SamplingInterval = 1000;
            DataType = "Int32";
            NormalMin = 0;
            NormalMax = 100;
        }

        public TagConfiguration Clone()
        {
            return new TagConfiguration
            {
                TagId = this.TagId,
                DeviceId = this.DeviceId,
                TagPath = this.TagPath,
                TagName = this.TagName,
                DataType = this.DataType,
                Unit = this.Unit,
                NormalMin = this.NormalMin,
                NormalMax = this.NormalMax,
                WarningMin = this.WarningMin,
                WarningMax = this.WarningMax,
                CriticalMin = this.CriticalMin,
                CriticalMax = this.CriticalMax,
                IsMonitored = this.IsMonitored,
                SamplingInterval = this.SamplingInterval
            };
        }

        public override string ToString() => $"{TagName} ({TagPath}) - {DataType}";

        #region INotifyPropertyChanged

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return false;
            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        #endregion
    }

    #endregion

    #region 历史数据模型

    /// <summary>
    /// 历史数据点
    /// </summary>
    public class HistoricalDataPoint : IComparable<HistoricalDataPoint>
    {
        private double _value;
        private DataQuality _quality;
        private DateTime _timestamp;

        /// <summary>
        /// 数据值
        /// </summary>
        public double Value
        {
            get => _value;
            set => _value = value;
        }

        /// <summary>
        /// 数据质量（枚举类型）
        /// </summary>
        public DataQuality Quality
        {
            get => _quality;
            set => _quality = value;
        }

        /// <summary>
        /// 质量字符串（用于数据库读写）
        /// </summary>
        public string QualityString
        {
            get => Quality.ToString();
            set
            {
                if (Enum.TryParse<DataQuality>(value, true, out var quality))
                    Quality = quality;
                else
                    Quality = DataQuality.Unknown;
            }
        }

        /// <summary>
        /// 时间戳
        /// </summary>
        public DateTime Timestamp
        {
            get => _timestamp;
            set => _timestamp = value;
        }

        /// <summary>
        /// 数据是否有效
        /// </summary>
        public bool IsValid => Quality == DataQuality.Good;

        public HistoricalDataPoint()
        {
            Timestamp = DateTime.Now;
            Quality = DataQuality.Good;
        }

        public HistoricalDataPoint(double value, DateTime timestamp, DataQuality quality = DataQuality.Good)
        {
            Value = value;
            Timestamp = timestamp;
            Quality = quality;
        }

        public int CompareTo(HistoricalDataPoint other)
        {
            if (other == null) return 1;
            return Timestamp.CompareTo(other.Timestamp);
        }

        public override string ToString() => $"{Timestamp:yyyy-MM-dd HH:mm:ss}: {Value} ({Quality})";
    }

    /// <summary>
    /// 历史数据集合扩展方法
    /// </summary>
    public static class HistoricalDataExtensions
    {
        public static IEnumerable<HistoricalDataPoint> GetValidPoints(this IEnumerable<HistoricalDataPoint> data)
        {
            return data?.Where(d => d.IsValid) ?? Enumerable.Empty<HistoricalDataPoint>();
        }

        public static IEnumerable<HistoricalDataPoint> GetInRange(
            this IEnumerable<HistoricalDataPoint> data, DateTime start, DateTime end)
        {
            return data?.Where(d => d.Timestamp >= start && d.Timestamp <= end)
                ?? Enumerable.Empty<HistoricalDataPoint>();
        }

        public static IEnumerable<HistoricalDataPoint> Resample(
            this IEnumerable<HistoricalDataPoint> data, TimeSpan interval)
        {
            var points = data?.OrderBy(d => d.Timestamp).ToList();
            if (points == null || points.Count == 0) yield break;

            var current = points[0].Timestamp;
            var end = points[points.Count - 1].Timestamp;

            while (current <= end)
            {
                var next = current + interval;
                var rangePoints = points.Where(p => p.Timestamp >= current && p.Timestamp < next).ToList();

                if (rangePoints.Count > 0)
                {
                    yield return new HistoricalDataPoint
                    {
                        Value = rangePoints.Average(p => p.Value),
                        Timestamp = current,
                        Quality = rangePoints.All(p => p.IsValid) ? DataQuality.Good : DataQuality.Uncertain
                    };
                }

                current = next;
            }
        }
    }

    #endregion

    #region 报警模型

    /// <summary>
    /// 报警记录
    /// </summary>
    public class AlarmRecord : INotifyPropertyChanged
    {
        private int _alarmId;
        private int _tagId;
        private int _deviceId;
        private AlarmLevel _alarmLevel;
        private AlarmType _alarmType;
        private string _message;
        private double _value;
        private double _threshold;
        private DateTime _occurredAt;
        private AlarmStatus _status;
        private DateTime? _acknowledgedAt;
        private string _acknowledgedBy;
        private DateTime? _clearedAt;

        public int AlarmId
        {
            get => _alarmId;
            set => SetProperty(ref _alarmId, value);
        }

        public int TagId
        {
            get => _tagId;
            set => SetProperty(ref _tagId, value);
        }

        public int DeviceId
        {
            get => _deviceId;
            set => SetProperty(ref _deviceId, value);
        }

        /// <summary>
        /// 报警级别（枚举类型）
        /// </summary>
        public AlarmLevel AlarmLevel
        {
            get => _alarmLevel;
            set => SetProperty(ref _alarmLevel, value);
        }

        /// <summary>
        /// 报警级别字符串（用于数据库读写）
        /// </summary>
        public string AlarmLevelString
        {
            get => AlarmLevel.ToString();
            set
            {
                if (Enum.TryParse<AlarmLevel>(value, true, out var level))
                    AlarmLevel = level;
                else
                    AlarmLevel = AlarmLevel.Warning;
            }
        }

        /// <summary>
        /// 报警类型（枚举类型）
        /// </summary>
        public AlarmType AlarmType
        {
            get => _alarmType;
            set => SetProperty(ref _alarmType, value);
        }

        /// <summary>
        /// 报警类型字符串（用于数据库读写）
        /// </summary>
        public string AlarmTypeString
        {
            get => AlarmType.ToString();
            set
            {
                if (Enum.TryParse<AlarmType>(value, true, out var type))
                    AlarmType = type;
                else
                    AlarmType = AlarmType.Threshold;
            }
        }

        public string Message
        {
            get => _message;
            set => SetProperty(ref _message, value);
        }

        public double Value
        {
            get => _value;
            set => SetProperty(ref _value, value);
        }

        public double Threshold
        {
            get => _threshold;
            set => SetProperty(ref _threshold, value);
        }

        public DateTime OccurredAt
        {
            get => _occurredAt;
            set => SetProperty(ref _occurredAt, value);
        }

        /// <summary>
        /// 报警状态（枚举类型）
        /// </summary>
        public AlarmStatus Status
        {
            get => _status;
            set => SetProperty(ref _status, value);
        }

        /// <summary>
        /// 状态字符串（用于数据库读写）
        /// </summary>
        public string StatusString
        {
            get => Status.ToString();
            set
            {
                if (Enum.TryParse<AlarmStatus>(value, true, out var status))
                    Status = status;
                else
                    Status = AlarmStatus.Active;
            }
        }

        public DateTime? AcknowledgedAt
        {
            get => _acknowledgedAt;
            set => SetProperty(ref _acknowledgedAt, value);
        }

        public string AcknowledgedBy
        {
            get => _acknowledgedBy;
            set => SetProperty(ref _acknowledgedBy, value);
        }

        public DateTime? ClearedAt
        {
            get => _clearedAt;
            set => SetProperty(ref _clearedAt, value);
        }

        public TimeSpan Duration => (ClearedAt ?? DateTime.Now) - OccurredAt;

        public bool IsActive => Status == AlarmStatus.Active;

        public AlarmRecord()
        {
            OccurredAt = DateTime.Now;
            Status = AlarmStatus.Active;
            AlarmType = AlarmType.Threshold;
        }

        public void Acknowledge(string acknowledgedBy)
        {
            if (Status == AlarmStatus.Active)
            {
                Status = AlarmStatus.Acknowledged;
                AcknowledgedAt = DateTime.Now;
                AcknowledgedBy = acknowledgedBy;
            }
        }

        public void Clear()
        {
            Status = AlarmStatus.Cleared;
            ClearedAt = DateTime.Now;
        }

        public AlarmRecord Clone()
        {
            return new AlarmRecord
            {
                AlarmId = this.AlarmId,
                TagId = this.TagId,
                DeviceId = this.DeviceId,
                AlarmLevel = this.AlarmLevel,
                AlarmType = this.AlarmType,
                Message = this.Message,
                Value = this.Value,
                Threshold = this.Threshold,
                OccurredAt = this.OccurredAt,
                Status = this.Status,
                AcknowledgedAt = this.AcknowledgedAt,
                AcknowledgedBy = this.AcknowledgedBy,
                ClearedAt = this.ClearedAt
            };
        }

        public override string ToString() => $"[{AlarmLevel}] {Message} @ {OccurredAt:HH:mm:ss}";

        #region INotifyPropertyChanged

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return false;
            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        #endregion
    }

    #endregion

    #region 维护模型

    /// <summary>
    /// 维护记录
    /// </summary>
    public class MaintenanceRecord
    {
        public int MaintenanceId { get; set; }

        public int DeviceId { get; set; }

        /// <summary>
        /// 维护类型（枚举类型）
        /// </summary>
        public MaintenanceType MaintenanceType { get; set; }

        /// <summary>
        /// 维护类型字符串（用于数据库读写）
        /// </summary>
        public string MaintenanceTypeString
        {
            get => MaintenanceType.ToString();
            set
            {
                if (Enum.TryParse<MaintenanceType>(value, true, out var type))
                    MaintenanceType = type;
                else
                    MaintenanceType = MaintenanceType.Preventive;
            }
        }

        public string Description { get; set; }

        public DateTime ScheduledDate { get; set; }

        public DateTime? CompletedDate { get; set; }

        /// <summary>
        /// 维护状态（枚举类型）
        /// </summary>
        public MaintenanceStatus Status { get; set; }

        /// <summary>
        /// 状态字符串（用于数据库读写）
        /// </summary>
        public string StatusString
        {
            get => Status.ToString();
            set
            {
                if (Enum.TryParse<MaintenanceStatus>(value, true, out var status))
                    Status = status;
                else
                    Status = MaintenanceStatus.Scheduled;
            }
        }

        public string AssignedTo { get; set; }

        public string Notes { get; set; }

        public bool IsOverdue => Status == MaintenanceStatus.Scheduled && ScheduledDate < DateTime.Now;

        public int DaysUntilScheduled => (ScheduledDate.Date - DateTime.Today).Days;

        public MaintenanceRecord()
        {
            ScheduledDate = DateTime.Now;
            Status = MaintenanceStatus.Scheduled;
            MaintenanceType = MaintenanceType.Preventive;
        }

        public void Start()
        {
            if (Status == MaintenanceStatus.Scheduled)
            {
                Status = MaintenanceStatus.InProgress;
            }
        }

        public void Complete(string notes = null)
        {
            if (Status == MaintenanceStatus.InProgress || Status == MaintenanceStatus.Scheduled)
            {
                Status = MaintenanceStatus.Completed;
                CompletedDate = DateTime.Now;
                if (!string.IsNullOrEmpty(notes))
                    Notes = notes;
            }
        }

        public void Cancel(string reason = null)
        {
            if (Status != MaintenanceStatus.Completed)
            {
                Status = MaintenanceStatus.Cancelled;
                if (!string.IsNullOrEmpty(reason))
                    Notes = $"取消原因: {reason}";
            }
        }

        public MaintenanceRecord Clone()
        {
            return new MaintenanceRecord
            {
                MaintenanceId = this.MaintenanceId,
                DeviceId = this.DeviceId,
                MaintenanceType = this.MaintenanceType,
                Description = this.Description,
                ScheduledDate = this.ScheduledDate,
                CompletedDate = this.CompletedDate,
                Status = this.Status,
                AssignedTo = this.AssignedTo,
                Notes = this.Notes
            };
        }

        public override string ToString() => $"[{MaintenanceType}] {Description} - {Status}";
    }

    #endregion

    #region 分析结果模型

    /// <summary>
    /// 健康评分结果
    /// </summary>
    public class HealthScore
    {
        public double Score { get; set; }

        /// <summary>
        /// 健康状态（枚举类型）
        /// </summary>
        public HealthStatus Status { get; set; }

        public string StatusDisplayName => Status switch
        {
            HealthStatus.Excellent => "优秀",
            HealthStatus.Good => "良好",
            HealthStatus.Warning => "警告",
            HealthStatus.Critical => "危急",
            _ => "未知"
        };

        public List<string> Issues { get; set; }

        public DateTime AnalyzedAt { get; set; }

        public int DataPointCount { get; set; }

        public string ScoreColor => Status switch
        {
            HealthStatus.Excellent => "#4CAF50",
            HealthStatus.Good => "#8BC34A",
            HealthStatus.Warning => "#FFC107",
            HealthStatus.Critical => "#F44336",
            _ => "#9E9E9E"
        };

        public HealthScore()
        {
            Issues = new List<string>();
            AnalyzedAt = DateTime.Now;
            Status = HealthStatus.Unknown;
        }

        public void UpdateStatusFromScore()
        {
            Status = Score switch
            {
                >= 90 => HealthStatus.Excellent,
                >= 70 => HealthStatus.Good,
                >= 50 => HealthStatus.Warning,
                _ => HealthStatus.Critical
            };
        }

        public void AddIssue(string issue)
        {
            Issues ??= new List<string>();
            if (!string.IsNullOrEmpty(issue) && !Issues.Contains(issue))
                Issues.Add(issue);
        }

        public override string ToString() => $"健康评分: {Score:F0} ({StatusDisplayName})";
    }

    /// <summary>
    /// 故障预测结果
    /// </summary>
    public class FaultPredictionResult
    {
        public bool HasSufficientData { get; set; }

        public double FailureProbability { get; set; }

        public double RemainingUsefulLife { get; set; }

        public string RecommendedAction { get; set; }

        public string Message { get; set; }

        public double Confidence { get; set; }

        public DateTime PredictedAt { get; set; }

        public AlarmLevel RiskLevel => FailureProbability switch
        {
            >= 0.8 => AlarmLevel.Emergency,
            >= 0.6 => AlarmLevel.Critical,
            >= 0.3 => AlarmLevel.Warning,
            _ => AlarmLevel.Info
        };

        public string RemainingLifeDescription
        {
            get
            {
                if (!HasSufficientData) return "数据不足";
                if (RemainingUsefulLife < 24) return $"{RemainingUsefulLife:F0} 小时";
                if (RemainingUsefulLife < 168) return $"{RemainingUsefulLife / 24:F1} 天";
                return $"{RemainingUsefulLife / 168:F1} 周";
            }
        }

        public FaultPredictionResult()
        {
            PredictedAt = DateTime.Now;
            Confidence = 0;
        }

        public override string ToString() =>
            HasSufficientData
                ? $"故障概率: {FailureProbability:P0}, 剩余寿命: {RemainingLifeDescription}"
                : "数据不足，无法预测";
    }

    /// <summary>
    /// 趋势分析结果
    /// </summary>
    public class TrendResult
    {
        /// <summary>
        /// 趋势类型（枚举类型）
        /// </summary>
        public TrendType Trend { get; set; }

        public string TrendDisplayName => Trend switch
        {
            TrendType.Stable => "稳定",
            TrendType.Rising => "上升",
            TrendType.Falling => "下降",
            _ => "数据不足"
        };

        public double Slope { get; set; }

        public double ChangeRate { get; set; }

        public double Confidence { get; set; }

        public DateTime AnalyzedAt { get; set; }

        public string TrendIcon => Trend switch
        {
            TrendType.Rising => "📈",
            TrendType.Falling => "📉",
            TrendType.Stable => "➡️",
            _ => "❓"
        };

        public TrendResult()
        {
            Trend = TrendType.InsufficientData;
            AnalyzedAt = DateTime.Now;
        }

        public void UpdateTrendFromSlope(double threshold = 0.01)
        {
            Trend = Math.Abs(Slope) < threshold
                ? TrendType.Stable
                : (Slope > 0 ? TrendType.Rising : TrendType.Falling);
        }

        public override string ToString() => $"趋势: {TrendDisplayName} (斜率: {Slope:F4}, 置信度: {Confidence:P0})";
    }

    /// <summary>
    /// 异常点
    /// </summary>
    public class AnomalyPoint
    {
        public DateTime Timestamp { get; set; }

        public double Value { get; set; }

        public double ExpectedValue { get; set; }

        public double Deviation { get; set; }

        public double ChangePercent { get; set; }

        public AlarmLevel Severity { get; set; }

        public bool IsSignificant => Math.Abs(Deviation) > 3;

        public AnomalyPoint()
        {
            Timestamp = DateTime.Now;
            Severity = AlarmLevel.Warning;
        }

        public override string ToString() => $"[{Timestamp:HH:mm:ss}] 值:{Value:F2}, 偏差:{Deviation:F2}σ";
    }

    /// <summary>
    /// 统计结果
    /// </summary>
    public class StatisticsResult
    {
        public int Count { get; set; }

        public double Average { get; set; }

        public double Min { get; set; }

        public double Max { get; set; }

        public double StandardDeviation { get; set; }

        public double Range { get; set; }

        public double Median { get; set; }

        public double Variance { get; set; }

        public double Sum { get; set; }

        public DateTime CalculatedAt { get; set; }

        public double CoefficientOfVariation =>
            Average != 0 ? (StandardDeviation / Math.Abs(Average)) * 100 : 0;

        public bool HasData => Count > 0;

        public StatisticsResult()
        {
            CalculatedAt = DateTime.Now;
        }

        public static StatisticsResult Calculate(IEnumerable<double> values)
        {
            var list = values?.ToList() ?? new List<double>();
            var result = new StatisticsResult { Count = list.Count };

            if (list.Count == 0) return result;

            result.Sum = list.Sum();
            result.Average = list.Average();
            result.Min = list.Min();
            result.Max = list.Max();
            result.Range = result.Max - result.Min;

            var sorted = list.OrderBy(x => x).ToList();
            result.Median = sorted.Count % 2 == 0
                ? (sorted[sorted.Count / 2 - 1] + sorted[sorted.Count / 2]) / 2.0
                : sorted[sorted.Count / 2];

            var sumOfSquares = list.Sum(v => Math.Pow(v - result.Average, 2));
            result.Variance = sumOfSquares / list.Count;
            result.StandardDeviation = Math.Sqrt(result.Variance);

            return result;
        }

        public static StatisticsResult Calculate(IEnumerable<HistoricalDataPoint> data)
        {
            return Calculate(data?.GetValidPoints().Select(d => d.Value));
        }

        public override string ToString() =>
            HasData
                ? $"统计: 平均={Average:F2}, 标准差={StandardDeviation:F2}, 范围=[{Min:F2}, {Max:F2}]"
                : "无数据";
    }

    #endregion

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

        /// <summary>
        /// 标签ID
        /// </summary>
        public int TagId
        {
            get => _tagId;
            set => SetProperty(ref _tagId, value);
        }

        /// <summary>
        /// 标签名称
        /// </summary>
        public string TagName
        {
            get => _tagName;
            set => SetProperty(ref _tagName, value);
        }

        /// <summary>
        /// 标签路径
        /// </summary>
        public string TagPath
        {
            get => _tagPath;
            set => SetProperty(ref _tagPath, value);
        }

        /// <summary>
        /// 当前值（字符串格式）
        /// </summary>
        public string Value
        {
            get => _value;
            set => SetProperty(ref _value, value);
        }

        /// <summary>
        /// 数据质量
        /// </summary>
        public string Quality
        {
            get => _quality;
            set => SetProperty(ref _quality, value);
        }

        /// <summary>
        /// 时间戳
        /// </summary>
        public DateTime Timestamp
        {
            get => _timestamp;
            set => SetProperty(ref _timestamp, value);
        }

        /// <summary>
        /// 单位
        /// </summary>
        public string Unit
        {
            get => _unit;
            set => SetProperty(ref _unit, value);
        }

        /// <summary>
        /// 是否处于报警状态
        /// </summary>
        public bool IsAlarm
        {
            get => _isAlarm;
            set => SetProperty(ref _isAlarm, value);
        }

        /// <summary>
        /// 格式化的时间戳
        /// </summary>
        public string TimestampDisplay => Timestamp.ToString("HH:mm:ss");

        /// <summary>
        /// 带单位的值显示
        /// </summary>
        public string ValueWithUnit => string.IsNullOrEmpty(Unit) ? Value : $"{Value} {Unit}";

        #region INotifyPropertyChanged

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return false;
            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        #endregion
    }


}
   
    