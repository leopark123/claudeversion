using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Runtime.CompilerServices;

namespace OpcPlcConnector.Models
{
    #region 枚举定义

    /// <summary>
    /// 标签作用域
    /// </summary>
    public enum PlcTagScope
    {
        [Description("控制器级别")] Controller,
        [Description("程序级别")] Program
    }

    /// <summary>
    /// LibPlcTag 支持的数据类型
    /// </summary>
    public enum PlcTagDataType
    {
        [Description("布尔 (1 bit)")] BOOL,
        [Description("有符号字节 (8 bit)")] SINT,
        [Description("有符号整数 (16 bit)")] INT,
        [Description("双精度整数 (32 bit)")] DINT,
        [Description("长整数 (64 bit)")] LINT,
        [Description("单精度浮点 (32 bit)")] REAL,
        [Description("双精度浮点 (64 bit)")] LREAL,
        [Description("字符串")] STRING
    }

    #endregion

    /// <summary>
    /// LibPlcTag 专用标签配置
    /// </summary>
    public class LibPlcTagConfiguration : INotifyPropertyChanged
    {
        #region 私有字段

        private int _tagId;
        private int _deviceId;
        private string _tagName;
        private string _tagPath;
        private PlcTagScope _scope;
        private string _programName;
        private PlcTagDataType _dataType;
        private string _unit;
        private double _normalMin;
        private double _normalMax;
        private double _warningMin;
        private double _warningMax;
        private double _criticalMin;
        private double _criticalMax;
        private bool _isMonitored;
        private int _samplingInterval;
        private string _description;
        private DateTime _createdAt;
        private DateTime? _lastTestedAt;
        private bool _testSuccess;

        #endregion

        #region 基本属性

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

        [Required(ErrorMessage = "标签名称不能为空")]
        [StringLength(100, ErrorMessage = "标签名称长度不能超过100字符")]
        public string TagName
        {
            get => _tagName;
            set => SetProperty(ref _tagName, value);
        }

        [Required(ErrorMessage = "标签路径不能为空")]
        [StringLength(200, ErrorMessage = "标签路径长度不能超过200字符")]
        public string TagPath
        {
            get => _tagPath;
            set
            {
                if (SetProperty(ref _tagPath, value))
                {
                    OnPropertyChanged(nameof(FullPath));
                }
            }
        }

        #endregion

        #region LibPlcTag 特有属性

        public PlcTagScope Scope
        {
            get => _scope;
            set
            {
                if (SetProperty(ref _scope, value))
                {
                    OnPropertyChanged(nameof(FullPath));
                    OnPropertyChanged(nameof(NeedsProgramName));
                }
            }
        }

        [StringLength(100, ErrorMessage = "程序名称长度不能超过100字符")]
        public string ProgramName
        {
            get => _programName;
            set
            {
                if (SetProperty(ref _programName, value))
                {
                    OnPropertyChanged(nameof(FullPath));
                }
            }
        }

        public PlcTagDataType DataType
        {
            get => _dataType;
            set
            {
                if (SetProperty(ref _dataType, value))
                {
                    OnPropertyChanged(nameof(DataTypeDescription));
                }
            }
        }

        #endregion

        #region 监控配置属性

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

        [Range(100, 3600000, ErrorMessage = "采样间隔必须在100-3600000毫秒之间")]
        public int SamplingInterval
        {
            get => _samplingInterval;
            set => SetProperty(ref _samplingInterval, value);
        }

        [StringLength(500, ErrorMessage = "描述长度不能超过500字符")]
        public string Description
        {
            get => _description;
            set => SetProperty(ref _description, value);
        }

        #endregion

        #region 时间戳属性

        public DateTime CreatedAt
        {
            get => _createdAt;
            set => SetProperty(ref _createdAt, value);
        }

        public DateTime? LastTestedAt
        {
            get => _lastTestedAt;
            set => SetProperty(ref _lastTestedAt, value);
        }

        public bool TestSuccess
        {
            get => _testSuccess;
            set => SetProperty(ref _testSuccess, value);
        }

        #endregion

        #region 计算属性

        public bool NeedsProgramName => Scope == PlcTagScope.Program;

        public string FullPath => GetFullPath();

        public string DataTypeDescription => GetDataTypeDescription();

        public bool HasBeenTested => LastTestedAt.HasValue;

        public string TestStatusDescription
        {
            get
            {
                if (!HasBeenTested) return "未测试";
                return TestSuccess ? $"✅ 成功 ({LastTestedAt:HH:mm:ss})" : $"❌ 失败 ({LastTestedAt:HH:mm:ss})";
            }
        }

        public double NormalRange => NormalMax - NormalMin;

        #endregion

        #region 构造函数

        public LibPlcTagConfiguration()
        {
            Scope = PlcTagScope.Controller;
            DataType = PlcTagDataType.DINT;
            CreatedAt = DateTime.Now;
            IsMonitored = true;
            SamplingInterval = 1000;
            NormalMin = 0;
            NormalMax = 100;
        }

        #endregion

        #region 公共方法

        /// <summary>
        /// 获取完整的标签路径（包含作用域）
        /// </summary>
        public string GetFullPath()
        {
            if (Scope == PlcTagScope.Controller)
            {
                return TagPath;
            }
            else if (Scope == PlcTagScope.Program && !string.IsNullOrEmpty(ProgramName))
            {
                if (TagPath.StartsWith("Program:", StringComparison.OrdinalIgnoreCase))
                    return TagPath;
                return $"Program:{ProgramName}.{TagPath}";
            }
            return TagPath;
        }

        /// <summary>
        /// 获取.NET数据类型
        /// </summary>
        public Type GetDotNetType()
        {
            switch (DataType)
            {
                case PlcTagDataType.BOOL: return typeof(bool);
                case PlcTagDataType.SINT: return typeof(sbyte);
                case PlcTagDataType.INT: return typeof(short);
                case PlcTagDataType.DINT: return typeof(int);
                case PlcTagDataType.LINT: return typeof(long);
                case PlcTagDataType.REAL: return typeof(float);
                case PlcTagDataType.LREAL: return typeof(double);
                case PlcTagDataType.STRING: return typeof(string);
                default: return typeof(int);
            }
        }

        /// <summary>
        /// 获取数据类型描述
        /// </summary>
        public string GetDataTypeDescription()
        {
            switch (DataType)
            {
                case PlcTagDataType.BOOL: return "布尔 (BOOL)";
                case PlcTagDataType.SINT: return "有符号字节 (SINT, -128~127)";
                case PlcTagDataType.INT: return "有符号整数 (INT, -32768~32767)";
                case PlcTagDataType.DINT: return "双精度整数 (DINT, ±2.1亿)";
                case PlcTagDataType.LINT: return "长整数 (LINT, ±9×10¹⁸)";
                case PlcTagDataType.REAL: return "单精度浮点 (REAL, 32位)";
                case PlcTagDataType.LREAL: return "双精度浮点 (LREAL, 64位)";
                case PlcTagDataType.STRING: return "字符串 (STRING)";
                default: return "未知类型";
            }
        }

        /// <summary>
        /// 获取字节大小
        /// </summary>
        public int GetByteSize()
        {
            switch (DataType)
            {
                case PlcTagDataType.BOOL: return 1;
                case PlcTagDataType.SINT: return 1;
                case PlcTagDataType.INT: return 2;
                case PlcTagDataType.DINT: return 4;
                case PlcTagDataType.LINT: return 8;
                case PlcTagDataType.REAL: return 4;
                case PlcTagDataType.LREAL: return 8;
                case PlcTagDataType.STRING: return 88;
                default: return 4;
            }
        }

        /// <summary>
        /// 获取默认值
        /// </summary>
        public object GetDefaultValue()
        {
            switch (DataType)
            {
                case PlcTagDataType.BOOL: return false;
                case PlcTagDataType.SINT: return (sbyte)0;
                case PlcTagDataType.INT: return (short)0;
                case PlcTagDataType.DINT: return 0;
                case PlcTagDataType.LINT: return 0L;
                case PlcTagDataType.REAL: return 0.0f;
                case PlcTagDataType.LREAL: return 0.0;
                case PlcTagDataType.STRING: return string.Empty;
                default: return 0;
            }
        }

        /// <summary>
        /// 转换值到正确类型
        /// </summary>
        public object ConvertValue(object value)
        {
            if (value == null) return GetDefaultValue();

            try
            {
                switch (DataType)
                {
                    case PlcTagDataType.BOOL: return Convert.ToBoolean(value);
                    case PlcTagDataType.SINT: return Convert.ToSByte(value);
                    case PlcTagDataType.INT: return Convert.ToInt16(value);
                    case PlcTagDataType.DINT: return Convert.ToInt32(value);
                    case PlcTagDataType.LINT: return Convert.ToInt64(value);
                    case PlcTagDataType.REAL: return Convert.ToSingle(value);
                    case PlcTagDataType.LREAL: return Convert.ToDouble(value);
                    case PlcTagDataType.STRING: return value.ToString();
                    default: return value;
                }
            }
            catch
            {
                return GetDefaultValue();
            }
        }

        /// <summary>
        /// 检查值是否在正常范围
        /// </summary>
        public bool IsInNormalRange(double value) => value >= NormalMin && value <= NormalMax;

        /// <summary>
        /// 检查值是否在警告范围
        /// </summary>
        public bool IsInWarningRange(double value) =>
            (value < NormalMin && value >= WarningMin) || (value > NormalMax && value <= WarningMax);

        /// <summary>
        /// 检查值是否在危急范围
        /// </summary>
        public bool IsInCriticalRange(double value) => value < CriticalMin || value > CriticalMax;

        /// <summary>
        /// 获取报警级别
        /// </summary>
        public AlarmLevel GetAlarmLevel(double value)
        {
            if (IsInCriticalRange(value)) return AlarmLevel.Critical;
            if (IsInWarningRange(value)) return AlarmLevel.Warning;
            return AlarmLevel.None;  // 正常状态返回 None
        }

        /// <summary>
        /// 记录测试结果
        /// </summary>
        public void RecordTestResult(bool success)
        {
            LastTestedAt = DateTime.Now;
            TestSuccess = success;
        }

        /// <summary>
        /// 验证配置
        /// </summary>
        public (bool IsValid, List<string> Errors) Validate()
        {
            var errors = new List<string>();

            if (string.IsNullOrWhiteSpace(TagPath))
                errors.Add("标签路径不能为空");

            if (string.IsNullOrWhiteSpace(TagName))
                errors.Add("标签名称不能为空");

            if (Scope == PlcTagScope.Program && string.IsNullOrWhiteSpace(ProgramName))
                errors.Add("程序作用域标签必须指定程序名称");

            if (SamplingInterval < 100)
                errors.Add("采样间隔不能小于100毫秒");

            if (NormalMin > NormalMax)
                errors.Add("正常范围最小值不能大于最大值");

            return (errors.Count == 0, errors);
        }

        /// <summary>
        /// 克隆
        /// </summary>
        public LibPlcTagConfiguration Clone()
        {
            return new LibPlcTagConfiguration
            {
                TagId = this.TagId,
                DeviceId = this.DeviceId,
                TagName = this.TagName,
                TagPath = this.TagPath,
                Scope = this.Scope,
                ProgramName = this.ProgramName,
                DataType = this.DataType,
                Unit = this.Unit,
                NormalMin = this.NormalMin,
                NormalMax = this.NormalMax,
                WarningMin = this.WarningMin,
                WarningMax = this.WarningMax,
                CriticalMin = this.CriticalMin,
                CriticalMax = this.CriticalMax,
                IsMonitored = this.IsMonitored,
                SamplingInterval = this.SamplingInterval,
                Description = this.Description,
                CreatedAt = this.CreatedAt,
                LastTestedAt = this.LastTestedAt,
                TestSuccess = this.TestSuccess
            };
        }

        #endregion

        #region 静态工厂方法

        public static LibPlcTagConfiguration CreateControllerTag(
            string tagName, string tagPath, PlcTagDataType dataType, int deviceId)
        {
            return new LibPlcTagConfiguration
            {
                TagName = tagName,
                TagPath = tagPath,
                DataType = dataType,
                DeviceId = deviceId,
                Scope = PlcTagScope.Controller
            };
        }

        public static LibPlcTagConfiguration CreateProgramTag(
            string tagName, string tagPath, string programName, PlcTagDataType dataType, int deviceId)
        {
            return new LibPlcTagConfiguration
            {
                TagName = tagName,
                TagPath = tagPath,
                ProgramName = programName,
                DataType = dataType,
                DeviceId = deviceId,
                Scope = PlcTagScope.Program
            };
        }

        #endregion

        public override string ToString()
        {
            string scopeStr = Scope == PlcTagScope.Program ? $"[{ProgramName}]" : "[Controller]";
            return $"{TagName} {scopeStr} ({DataType}) - {FullPath}";
        }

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

    #region 扩展方法

    public static class PlcTagDataTypeExtensions
    {
        public static string GetDescription(this PlcTagDataType dataType)
        {
            var field = dataType.GetType().GetField(dataType.ToString());
            var attribute = (DescriptionAttribute)Attribute.GetCustomAttribute(field, typeof(DescriptionAttribute));
            return attribute?.Description ?? dataType.ToString();
        }

        public static PlcTagDataType FromDotNetType(Type type)
        {
            if (type == typeof(bool)) return PlcTagDataType.BOOL;
            if (type == typeof(sbyte)) return PlcTagDataType.SINT;
            if (type == typeof(short)) return PlcTagDataType.INT;
            if (type == typeof(int)) return PlcTagDataType.DINT;
            if (type == typeof(long)) return PlcTagDataType.LINT;
            if (type == typeof(float)) return PlcTagDataType.REAL;
            if (type == typeof(double)) return PlcTagDataType.LREAL;
            if (type == typeof(string)) return PlcTagDataType.STRING;
            return PlcTagDataType.DINT;
        }
    }

    public static class PlcTagScopeExtensions
    {
        public static string GetDescription(this PlcTagScope scope)
        {
            var field = scope.GetType().GetField(scope.ToString());
            var attribute = (DescriptionAttribute)Attribute.GetCustomAttribute(field, typeof(DescriptionAttribute));
            return attribute?.Description ?? scope.ToString();
        }
    }

    #endregion
}