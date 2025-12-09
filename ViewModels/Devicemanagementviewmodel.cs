using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpcPlcConnector.Models;
using OpcPlcConnector.Services;

namespace OpcPlcConnector.ViewModels
{
    /// <summary>
    /// 设备管理页面视图模型
    /// 功能：设备CRUD、连接测试、状态监控
    /// </summary>
    public partial class DeviceManagementViewModel : ObservableObject
    {
        #region 私有字段

        private readonly DatabaseManager _dbManager;
        private readonly PlcCommunicationManager _plcManager;
        private readonly IDialogService _dialogService;

        #endregion

        #region 可观察属性

        /// <summary>
        /// 搜索文本
        /// </summary>
        [ObservableProperty]
        private string _searchText = string.Empty;

        /// <summary>
        /// 选中的设备
        /// </summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(SaveDeviceCommand))]
        [NotifyCanExecuteChangedFor(nameof(DeleteDeviceCommand))]
        [NotifyCanExecuteChangedFor(nameof(TestConnectionCommand))]
        private DeviceDisplayItem _selectedDevice;

        /// <summary>
        /// 是否处于编辑模式（新增或编辑）
        /// </summary>
        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(SaveDeviceCommand))]
        private bool _isEditing;

        /// <summary>
        /// 是否正在测试连接
        /// </summary>
        [ObservableProperty]
        private bool _isTesting;

        /// <summary>
        /// 设备总数
        /// </summary>
        [ObservableProperty]
        private int _totalDeviceCount;

        /// <summary>
        /// 正常状态数量
        /// </summary>
        [ObservableProperty]
        private int _normalCount;

        /// <summary>
        /// 警告状态数量
        /// </summary>
        [ObservableProperty]
        private int _warningCount;

        /// <summary>
        /// 故障状态数量
        /// </summary>
        [ObservableProperty]
        private int _faultCount;

        #endregion

        #region 编辑表单属性

        [ObservableProperty]
        private string _editDeviceName = string.Empty;

        [ObservableProperty]
        private string _editDeviceType = string.Empty;

        [ObservableProperty]
        private string _editLocation = string.Empty;

        [ObservableProperty]
        private DateTime _editInstallDate = DateTime.Now;

        [ObservableProperty]
        private DeviceStatus _editStatus = DeviceStatus.Normal;

        /// <summary>
        /// 是否为新增模式
        /// </summary>
        [ObservableProperty]
        private bool _isNewDevice;

        #endregion

        #region 集合属性

        /// <summary>
        /// 设备列表
        /// </summary>
        public ObservableCollection<DeviceDisplayItem> Devices { get; } = new();

        /// <summary>
        /// 过滤后的设备列表（用于搜索）
        /// </summary>
        public ObservableCollection<DeviceDisplayItem> FilteredDevices { get; } = new();

        /// <summary>
        /// 设备类型列表
        /// </summary>
        public ObservableCollection<string> DeviceTypes { get; } = new()
        {
            "Allen-Bradley ControlLogix",
            "Allen-Bradley CompactLogix",
            "Allen-Bradley Micro800",
            "Siemens S7-1200",
            "Siemens S7-1500",
            "Siemens S7-300/400",
            "Modbus TCP Device",
            "OPC UA Server",
            "OPC DA Server",
            "其他设备"
        };

        /// <summary>
        /// 设备状态列表
        /// </summary>
        public ObservableCollection<DeviceStatus> DeviceStatuses { get; } = new()
        {
            DeviceStatus.Normal,
            DeviceStatus.Warning,
            DeviceStatus.Fault,
            DeviceStatus.Offline
        };

        #endregion

        #region 构造函数

        public DeviceManagementViewModel(
            DatabaseManager dbManager,
            PlcCommunicationManager plcManager,
            IDialogService dialogService)
        {
            _dbManager = dbManager ?? throw new ArgumentNullException(nameof(dbManager));
            _plcManager = plcManager ?? throw new ArgumentNullException(nameof(plcManager));
            _dialogService = dialogService ?? throw new ArgumentNullException(nameof(dialogService));

            System.Diagnostics.Debug.WriteLine("🏗️ DeviceManagementViewModel 构造函数开始");

            // 加载设备列表
            LoadDevices();

            System.Diagnostics.Debug.WriteLine("✅ DeviceManagementViewModel 初始化完成");
        }

        #endregion

        #region 命令

        /// <summary>
        /// 添加设备
        /// </summary>
        [RelayCommand]
        private void AddDevice()
        {
            // 清空编辑表单
            EditDeviceName = string.Empty;
            EditDeviceType = DeviceTypes.FirstOrDefault() ?? string.Empty;
            EditLocation = string.Empty;
            EditInstallDate = DateTime.Now;
            EditStatus = DeviceStatus.Normal;

            IsNewDevice = true;
            IsEditing = true;
            SelectedDevice = null;

            System.Diagnostics.Debug.WriteLine("📝 进入新增设备模式");
        }

        /// <summary>
        /// 保存设备
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanSaveDevice))]
        private void SaveDevice()
        {
            try
            {
                // 验证
                if (string.IsNullOrWhiteSpace(EditDeviceName))
                {
                    _dialogService.ShowMessage("设备名称不能为空", "验证失败");
                    return;
                }

                if (IsNewDevice)
                {
                    // 新增设备
                    var newDevice = new Device
                    {
                        DeviceName = EditDeviceName.Trim(),
                        DeviceType = EditDeviceType,
                        Location = EditLocation?.Trim() ?? string.Empty,
                        InstallDate = EditInstallDate,
                        Status = EditStatus
                    };

                    int newId = _dbManager.AddDevice(newDevice);
                    System.Diagnostics.Debug.WriteLine($"✅ 新增设备成功，ID: {newId}");
                    _dialogService.ShowMessage($"设备 [{EditDeviceName}] 添加成功", "成功");
                }
                else if (SelectedDevice != null)
                {
                    // 更新设备
                    SelectedDevice.Device.DeviceName = EditDeviceName.Trim();
                    SelectedDevice.Device.DeviceType = EditDeviceType;
                    SelectedDevice.Device.Location = EditLocation?.Trim() ?? string.Empty;
                    SelectedDevice.Device.InstallDate = EditInstallDate;
                    SelectedDevice.Device.Status = EditStatus;

                    _dbManager.UpdateDevice(SelectedDevice.Device);
                    System.Diagnostics.Debug.WriteLine($"✅ 更新设备成功，ID: {SelectedDevice.Device.DeviceId}");
                    _dialogService.ShowMessage($"设备 [{EditDeviceName}] 更新成功", "成功");
                }

                // 刷新列表
                LoadDevices();
                IsEditing = false;
                IsNewDevice = false;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 保存设备失败: {ex.Message}");
                _dialogService.ShowMessage($"保存失败: {ex.Message}", "错误");
            }
        }

        private bool CanSaveDevice() => IsEditing;

        /// <summary>
        /// 删除设备
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanDeleteDevice))]
        private void DeleteDevice()
        {
            if (SelectedDevice == null) return;

            try
            {
                var deviceName = SelectedDevice.Device.DeviceName;
                var tagCount = SelectedDevice.TagCount;

                string message = tagCount > 0
                    ? $"确定要删除设备 [{deviceName}] 吗？\n\n⚠️ 该设备关联了 {tagCount} 个标签，删除后标签也将被删除！"
                    : $"确定要删除设备 [{deviceName}] 吗？";

                if (_dialogService.ShowConfirm(message, "确认删除"))
                {
                    _dbManager.DeleteDevice(SelectedDevice.Device.DeviceId);
                    System.Diagnostics.Debug.WriteLine($"✅ 删除设备成功: {deviceName}");
                    _dialogService.ShowMessage($"设备 [{deviceName}] 已删除", "成功");

                    // 刷新列表
                    LoadDevices();
                    SelectedDevice = null;
                    IsEditing = false;
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 删除设备失败: {ex.Message}");
                _dialogService.ShowMessage($"删除失败: {ex.Message}", "错误");
            }
        }

        private bool CanDeleteDevice() => SelectedDevice != null && !IsNewDevice;

        /// <summary>
        /// 测试连接
        /// </summary>
        [RelayCommand(CanExecute = nameof(CanTestConnection))]
        private async void TestConnection()
        {
            if (SelectedDevice == null) return;

            try
            {
                IsTesting = true;
                System.Diagnostics.Debug.WriteLine($"🔗 开始测试连接: {SelectedDevice.Device.DeviceName}");

                // 根据设备类型判断使用哪种协议测试
                bool success = false;
                string message = string.Empty;

                var deviceType = SelectedDevice.Device.DeviceType?.ToLower() ?? string.Empty;

                if (deviceType.Contains("allen-bradley") || deviceType.Contains("controllogix") ||
                    deviceType.Contains("compactlogix") || deviceType.Contains("micro800"))
                {
                    // EtherNet/IP (LibPlcTag)
                    message = "Allen-Bradley 设备需要在协议配置中配置 IP 地址后测试连接";
                    success = false;
                }
                else if (deviceType.Contains("opc ua"))
                {
                    // OPC UA
                    message = "OPC UA 设备需要在协议配置中配置服务器地址后测试连接";
                    success = false;
                }
                else if (deviceType.Contains("opc da"))
                {
                    // OPC DA
                    message = "OPC DA 设备需要在协议配置中选择服务器后测试连接";
                    success = false;
                }
                else
                {
                    message = "请在协议配置页面测试具体的连接参数";
                    success = false;
                }

                // 模拟测试延迟
                await System.Threading.Tasks.Task.Delay(500);

                // 更新设备状态
                if (success)
                {
                    SelectedDevice.Device.Status = DeviceStatus.Normal;
                    _dbManager.UpdateDevice(SelectedDevice.Device);
                    _dialogService.ShowMessage($"设备 [{SelectedDevice.Device.DeviceName}] 连接成功！", "测试成功");
                }
                else
                {
                    _dialogService.ShowMessage(message, "提示");
                }

                // 刷新显示
                OnPropertyChanged(nameof(SelectedDevice));
                UpdateStatistics();
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 测试连接失败: {ex.Message}");

                // 更新状态为故障
                if (SelectedDevice != null)
                {
                    SelectedDevice.Device.Status = DeviceStatus.Fault;
                    _dbManager.UpdateDevice(SelectedDevice.Device);
                }

                _dialogService.ShowMessage($"连接测试失败: {ex.Message}", "测试失败");
                UpdateStatistics();
            }
            finally
            {
                IsTesting = false;
            }
        }

        private bool CanTestConnection() => SelectedDevice != null && !IsTesting && !IsNewDevice;

        /// <summary>
        /// 刷新设备列表
        /// </summary>
        [RelayCommand]
        private void RefreshDevices()
        {
            LoadDevices();
            System.Diagnostics.Debug.WriteLine("🔄 设备列表已刷新");
        }

        /// <summary>
        /// 取消编辑
        /// </summary>
        [RelayCommand]
        private void CancelEdit()
        {
            IsEditing = false;
            IsNewDevice = false;

            // 如果有选中的设备，恢复显示
            if (SelectedDevice != null)
            {
                LoadEditForm(SelectedDevice);
            }
        }

        #endregion

        #region 属性变化处理

        partial void OnSearchTextChanged(string value)
        {
            FilterDevices();
        }

        partial void OnSelectedDeviceChanged(DeviceDisplayItem value)
        {
            if (value != null && !IsNewDevice)
            {
                LoadEditForm(value);
                IsEditing = true;
            }
        }

        #endregion

        #region 私有方法

        /// <summary>
        /// 加载设备列表
        /// </summary>
        private void LoadDevices()
        {
            try
            {
                Devices.Clear();
                FilteredDevices.Clear();

                var devices = _dbManager.GetAllDevices();
                var opcTags = _dbManager.GetAllTagConfigurations();
                var libPlcTags = _dbManager.GetAllLibPlcTagConfigurations();

                foreach (var device in devices)
                {
                    // 计算关联的标签数量
                    int tagCount = opcTags.Count(t => t.DeviceId == device.DeviceId)
                                 + libPlcTags.Count(t => t.DeviceId == device.DeviceId);

                    var displayItem = new DeviceDisplayItem
                    {
                        Device = device,
                        TagCount = tagCount
                    };

                    Devices.Add(displayItem);
                    FilteredDevices.Add(displayItem);
                }

                UpdateStatistics();
                System.Diagnostics.Debug.WriteLine($"📋 已加载 {Devices.Count} 台设备");
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine($"❌ 加载设备列表失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 过滤设备列表
        /// </summary>
        private void FilterDevices()
        {
            FilteredDevices.Clear();

            var filtered = string.IsNullOrWhiteSpace(SearchText)
                ? Devices
                : Devices.Where(d =>
                    (d.Device.DeviceName?.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (d.Device.DeviceType?.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ?? false) ||
                    (d.Device.Location?.Contains(SearchText, StringComparison.OrdinalIgnoreCase) ?? false));

            foreach (var device in filtered)
            {
                FilteredDevices.Add(device);
            }
        }

        /// <summary>
        /// 加载编辑表单
        /// </summary>
        private void LoadEditForm(DeviceDisplayItem item)
        {
            if (item?.Device == null) return;

            EditDeviceName = item.Device.DeviceName ?? string.Empty;
            EditDeviceType = item.Device.DeviceType ?? string.Empty;
            EditLocation = item.Device.Location ?? string.Empty;
            EditInstallDate = item.Device.InstallDate;
            EditStatus = item.Device.Status;
        }

        /// <summary>
        /// 更新统计信息
        /// </summary>
        private void UpdateStatistics()
        {
            TotalDeviceCount = Devices.Count;
            NormalCount = Devices.Count(d => d.Device.Status == DeviceStatus.Normal);
            WarningCount = Devices.Count(d => d.Device.Status == DeviceStatus.Warning);
            FaultCount = Devices.Count(d => d.Device.Status == DeviceStatus.Fault || d.Device.Status == DeviceStatus.Offline);
        }

        #endregion
    }

    #region 辅助类

    /// <summary>
    /// 设备显示项（扩展设备信息，包含标签数量）
    /// </summary>
    public class DeviceDisplayItem : INotifyPropertyChanged
    {
        private Device _device;
        private int _tagCount;

        public Device Device
        {
            get => _device;
            set { _device = value; OnPropertyChanged(); OnPropertyChanged(nameof(StatusColor)); OnPropertyChanged(nameof(StatusText)); }
        }

        public int TagCount
        {
            get => _tagCount;
            set { _tagCount = value; OnPropertyChanged(); OnPropertyChanged(nameof(TagCountText)); }
        }

        /// <summary>
        /// 标签数量显示文本
        /// </summary>
        public string TagCountText => $"{TagCount} 个标签";

        /// <summary>
        /// 状态颜色
        /// </summary>
        public string StatusColor => Device?.Status switch
        {
            DeviceStatus.Normal => "#34A853",   // 绿色
            DeviceStatus.Warning => "#FBBC04",  // 黄色
            DeviceStatus.Fault => "#EA4335",    // 红色
            DeviceStatus.Offline => "#9AA0A6",  // 灰色
            _ => "#9AA0A6"
        };

        /// <summary>
        /// 状态文本
        /// </summary>
        public string StatusText => Device?.Status switch
        {
            DeviceStatus.Normal => "正常",
            DeviceStatus.Warning => "警告",
            DeviceStatus.Fault => "故障",
            DeviceStatus.Offline => "离线",
            _ => "未知"
        };

        public event PropertyChangedEventHandler PropertyChanged;

        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }

    #endregion
}