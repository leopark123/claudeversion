using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace OpcPlcConnector.Models
{
    #region 枚举定义

    /// <summary>
    /// 用户角色
    /// </summary>
    public enum UserRole
    {
        [Description("操作员")] Operator = 1,
        [Description("工程师")] Engineer = 2,
        [Description("管理员")] Administrator = 3
    }

    /// <summary>
    /// 系统权限枚举
    /// </summary>
    public enum Permission
    {
        // 数据查看权限
        [Description("查看实时数据")] ViewRealtimeData = 1,
        [Description("查看历史数据")] ViewHistoricalData = 2,
        [Description("查看报警信息")] ViewAlarms = 3,
        [Description("查看分析报告")] ViewAnalysis = 4,

        // 设备操作权限
        [Description("连接设备")] ConnectDevice = 10,
        [Description("读取标签")] ReadTag = 11,
        [Description("写入标签")] WriteTag = 12,
        [Description("启动/停止采集")] StartStopCollection = 13,

        // 配置管理权限
        [Description("管理设备配置")] ManageDeviceConfig = 20,
        [Description("管理标签配置")] ManageTagConfig = 21,
        [Description("修改报警阈值")] ModifyAlarmThresholds = 22,
        [Description("导入/导出配置")] ImportExportConfig = 23,

        // 系统管理权限
        [Description("管理用户")] ManageUsers = 30,
        [Description("查看系统日志")] ViewSystemLogs = 31,
        [Description("修改系统设置")] ModifySystemSettings = 32,
        [Description("数据库管理")] DatabaseManagement = 33
    }

    #endregion

    #region 用户实体

    /// <summary>
    /// 用户实体类
    /// </summary>
    public class User : INotifyPropertyChanged
    {
        private int _userId;
        private string _username;
        private string _passwordHash;
        private string _fullName;
        private string _email;
        private UserRole _role;
        private bool _isActive;
        private DateTime _createdAt;
        private DateTime? _lastLoginAt;
        private string _lastLoginIp;
        private string _rememberToken;
        private DateTime? _rememberTokenExpiry;

        #region 属性

        /// <summary>
        /// 用户ID
        /// </summary>
        public int UserId
        {
            get => _userId;
            set => SetProperty(ref _userId, value);
        }

        /// <summary>
        /// 用户名（登录名）
        /// </summary>
        public string Username
        {
            get => _username;
            set => SetProperty(ref _username, value);
        }

        /// <summary>
        /// 密码哈希
        /// </summary>
        public string PasswordHash
        {
            get => _passwordHash;
            set => SetProperty(ref _passwordHash, value);
        }

        /// <summary>
        /// 真实姓名
        /// </summary>
        public string FullName
        {
            get => _fullName;
            set => SetProperty(ref _fullName, value);
        }

        /// <summary>
        /// 邮箱
        /// </summary>
        public string Email
        {
            get => _email;
            set => SetProperty(ref _email, value);
        }

        /// <summary>
        /// 角色
        /// </summary>
        public UserRole Role
        {
            get => _role;
            set => SetProperty(ref _role, value);
        }

        /// <summary>
        /// 角色字符串（用于数据库读写）
        /// </summary>
        public string RoleString
        {
            get => Role.ToString();
            set
            {
                if (Enum.TryParse<UserRole>(value, true, out var role))
                    Role = role;
                else
                    Role = UserRole.Operator;
            }
            /// <summary>
            /// 角色中文描述（用于UI绑定）
            /// </summary>
        }
        public string RoleDescription => Role switch
        {
            UserRole.Administrator => "管理员",
            UserRole.Engineer => "工程师",
            UserRole.Operator => "操作员",
            _ => "未知"
        };

        /// <summary>
        /// 是否启用
        /// </summary>
        public bool IsActive
        {
            get => _isActive;
            set => SetProperty(ref _isActive, value);
        }

        /// <summary>
        /// 创建时间
        /// </summary>
        public DateTime CreatedAt
        {
            get => _createdAt;
            set => SetProperty(ref _createdAt, value);
        }

        /// <summary>
        /// 最后登录时间
        /// </summary>
        public DateTime? LastLoginAt
        {
            get => _lastLoginAt;
            set => SetProperty(ref _lastLoginAt, value);
        }

        /// <summary>
        /// 最后登录IP
        /// </summary>
        public string LastLoginIp
        {
            get => _lastLoginIp;
            set => SetProperty(ref _lastLoginIp, value);
        }

        /// <summary>
        /// 记住登录令牌
        /// </summary>
        public string RememberToken
        {
            get => _rememberToken;
            set => SetProperty(ref _rememberToken, value);
        }

        /// <summary>
        /// 令牌过期时间
        /// </summary>
        public DateTime? RememberTokenExpiry
        {
            get => _rememberTokenExpiry;
            set => SetProperty(ref _rememberTokenExpiry, value);
        }

        #endregion

        #region 方法

        /// <summary>
        /// 检查是否有指定权限
        /// </summary>
        public bool HasPermission(Permission permission)
        {
            var rolePermissions = GetRolePermissions(Role);
            return rolePermissions.Contains(permission);
        }

        /// <summary>
        /// 获取角色的所有权限
        /// </summary>
        public static HashSet<Permission> GetRolePermissions(UserRole role)
        {
            switch (role)
            {
                case UserRole.Administrator:
                    // 管理员拥有所有权限
                    return new HashSet<Permission>((Permission[])Enum.GetValues(typeof(Permission)));

                case UserRole.Engineer:
                    // 工程师权限
                    return new HashSet<Permission>
                    {
                        // 数据查看
                        Permission.ViewRealtimeData,
                        Permission.ViewHistoricalData,
                        Permission.ViewAlarms,
                        Permission.ViewAnalysis,
                        // 设备操作
                        Permission.ConnectDevice,
                        Permission.ReadTag,
                        Permission.WriteTag,
                        Permission.StartStopCollection,
                        // 配置管理
                        Permission.ManageDeviceConfig,
                        Permission.ManageTagConfig,
                        Permission.ModifyAlarmThresholds,
                        Permission.ImportExportConfig,
                        // 系统日志
                        Permission.ViewSystemLogs
                    };

                case UserRole.Operator:
                    // 操作员权限（只读）
                    return new HashSet<Permission>
                    {
                        Permission.ViewRealtimeData,
                        Permission.ViewHistoricalData,
                        Permission.ViewAlarms,
                        Permission.ViewAnalysis,
                        Permission.ReadTag
                    };

                default:
                    return new HashSet<Permission>();
            }
        }

        /// <summary>
        /// 克隆用户对象
        /// </summary>
        public User Clone()
        {
            return new User
            {
                UserId = this.UserId,
                Username = this.Username,
                PasswordHash = this.PasswordHash,
                FullName = this.FullName,
                Email = this.Email,
                Role = this.Role,
                IsActive = this.IsActive,
                CreatedAt = this.CreatedAt,
                LastLoginAt = this.LastLoginAt,
                LastLoginIp = this.LastLoginIp,
                RememberToken = this.RememberToken,
                RememberTokenExpiry = this.RememberTokenExpiry
            };
        }

        #endregion

        #region INotifyPropertyChanged

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string propertyName = null)
        {
            if (EqualityComparer<T>.Default.Equals(field, value))
                return false;

            field = value;
            OnPropertyChanged(propertyName);
            return true;
        }

        #endregion
    }

    #endregion

    #region 操作日志实体

    /// <summary>
    /// 操作日志实体类
    /// </summary>
    public class OperationLog
    {
        /// <summary>
        /// 日志ID
        /// </summary>
        public int LogId { get; set; }

        /// <summary>
        /// 用户ID
        /// </summary>
        public int UserId { get; set; }

        /// <summary>
        /// 用户名
        /// </summary>
        public string Username { get; set; }

        /// <summary>
        /// 操作名称
        /// </summary>
        public string Operation { get; set; }

        /// <summary>
        /// 操作描述
        /// </summary>
        public string Description { get; set; }

        /// <summary>
        /// IP地址
        /// </summary>
        public string IpAddress { get; set; }

        /// <summary>
        /// 是否成功
        /// </summary>
        public bool IsSuccess { get; set; }

        /// <summary>
        /// 错误消息
        /// </summary>
        public string ErrorMessage { get; set; }

        /// <summary>
        /// 创建时间
        /// </summary>
        public DateTime CreatedAt { get; set; }

        public override string ToString()
        {
            string status = IsSuccess ? "✓" : "✗";
            return $"[{CreatedAt:HH:mm:ss}] {status} {Username}: {Operation} - {Description}";
        }
    }

    #endregion
}