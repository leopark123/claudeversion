using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpcPlcConnector.Models;
using OpcPlcConnector.Services;

namespace OpcPlcConnector.ViewModels
{
    /// <summary>
    /// OPC UA 配置窗口视图模型
    /// </summary>
    public partial class OpcUaConfigViewModel : ObservableObject
    {
        #region 依赖注入的服务

        private readonly DatabaseManager _db;
        private readonly PlcCommunicationManager _plc;
        private readonly IDialogService _dialogService;

        #endregion

        #region 集合属性

        public ObservableCollection<Device> Devices { get; } = new();
        public ObservableCollection<TagConfiguration> Tags { get; } = new();

        #endregion

        #region 可观察属性

        [ObservableProperty]
        [NotifyPropertyChangedFor(nameof(HasDeviceSelected))]
        [NotifyCanExecuteChangedFor(nameof(EditDeviceCommand))]
        [NotifyCanExecuteChangedFor(nameof(DeleteDeviceCommand))]
        [NotifyCanExecuteChangedFor(nameof(AddTagCommand))]
        [NotifyCanExecuteChangedFor(nameof(ImportTagsCommand))]
        private Device _selectedDevice;

        [ObservableProperty]
        [NotifyCanExecuteChangedFor(nameof(EditTagCommand))]
        [NotifyCanExecuteChangedFor(nameof(DeleteTagCommand))]
        [NotifyCanExecuteChangedFor(nameof(TestTagCommand))]
        private TagConfiguration _selectedTag;

        #endregion

        #region 计算属性

        public bool HasDeviceSelected => SelectedDevice != null;

        #endregion

        #region 构造函数

        public OpcUaConfigViewModel(
            DatabaseManager db,
            PlcCommunicationManager plc,
            IDialogService dialog)
        {
            _db = db ?? throw new ArgumentNullException(nameof(db));
            _plc = plc ?? throw new ArgumentNullException(nameof(plc));
            _dialogService = dialog ?? throw new ArgumentNullException(nameof(dialog));

            LoadDevices();
        }

        #endregion

        #region 设备管理命令

        [RelayCommand]
        private void AddDevice()
        {
            var newDevice = new Device
            {
                InstallDate = DateTime.Now,
                Status = DeviceStatus.Normal
            };

            if (_dialogService.ShowDeviceEditDialog(newDevice))
            {
                _db.AddDevice(newDevice);
                LoadDevices();
            }
        }

        [RelayCommand(CanExecute = nameof(HasDeviceSelected))]
        private void EditDevice()
        {
            if (_dialogService.ShowDeviceEditDialog(SelectedDevice))
            {
                _db.UpdateDevice(SelectedDevice);
                LoadDevices();
            }
        }

        [RelayCommand(CanExecute = nameof(HasDeviceSelected))]
        private void DeleteDevice()
        {
            if (_dialogService.ShowConfirm(
                $"确定删除设备 '{SelectedDevice.DeviceName}' 吗?\n\n这将同时删除该设备的所有标签配置。",
                "删除确认"))
            {
                _db.DeleteDevice(SelectedDevice.DeviceId);
                LoadDevices();
                Tags.Clear();
            }
        }

        #endregion

        #region 标签管理命令

        [RelayCommand(CanExecute = nameof(HasDeviceSelected))]
        private void AddTag()
        {
            var newTag = new TagConfiguration
            {
                DeviceId = SelectedDevice.DeviceId,
                IsMonitored = true,
                SamplingInterval = 1000
            };

            if (_dialogService.ShowOpcUaTagEditDialog(newTag, SelectedDevice.DeviceId, _plc))
            {
                _db.AddTagConfiguration(newTag);
                LoadTags();
            }
        }

        [RelayCommand(CanExecute = nameof(CanEditTag))]
        private void EditTag()
        {
            if (_dialogService.ShowOpcUaTagEditDialog(SelectedTag, SelectedDevice.DeviceId, _plc))
            {
                _db.UpdateTagConfiguration(SelectedTag);
                LoadTags();
            }
        }

        private bool CanEditTag() => SelectedTag != null;

        [RelayCommand(CanExecute = nameof(CanEditTag))]
        private void DeleteTag()
        {
            if (_dialogService.ShowConfirm(
                $"确定删除标签 '{SelectedTag.TagName}' 吗?",
                "删除确认"))
            {
                _db.DeleteTag(SelectedTag.TagId);
                LoadTags();
            }
        }

        [RelayCommand(CanExecute = nameof(CanTestTag))]
        private void TestTag()
        {
            if (!_plc.IsConnected)
            {
                _dialogService.ShowMessage("请先在主界面连接到 OPC UA 服务器", "提示");
                return;
            }

            if (_plc.CurrentMode != CommunicationMode.OPC_UA)
            {
                _dialogService.ShowMessage("当前连接模式不是 OPC UA，无法测试", "模式错误");
                return;
            }

            try
            {
                Type type = GetTypeFromString(SelectedTag.DataType);
                var value = _plc.Read(SelectedTag.TagPath, type);

                _dialogService.ShowMessage(
                    $"✅ 读取成功!\n\n" +
                    $"标签: {SelectedTag.TagName}\n" +
                    $"NodeId: {SelectedTag.TagPath}\n" +
                    $"值: {value} {SelectedTag.Unit}",
                    "测试成功");
            }
            catch (Exception ex)
            {
                _dialogService.ShowMessage(
                    $"❌ 读取失败\n\n{ex.Message}",
                    "测试失败");
            }
        }

        private bool CanTestTag() => SelectedTag != null;

        #endregion

        #region CSV 导入导出命令

        [RelayCommand]
        private void DownloadTemplate()
        {
            string filePath = _dialogService.ShowSaveFileDialog(
                "CSV 文件 (*.csv)|*.csv",
                "OpcUaTagTemplate.csv");

            if (string.IsNullOrEmpty(filePath))
                return;

            try
            {
                var template = new StringBuilder();
                template.AppendLine("标签名,NodeId,数据类型,单位,采样间隔(ms)");
                template.AppendLine("温度传感器1,ns=2;s=Device1.Temperature,Float,°C,1000");
                template.AppendLine("压力传感器1,ns=2;s=Device1.Pressure,Float,kPa,1000");
                template.AppendLine("开关状态,ns=2;s=Device1.Switch,Bool,,500");
                template.AppendLine("计数器,ns=2;s=Device1.Counter,Int,次,2000");
                template.AppendLine("设备名称,ns=2;s=Device1.Name,String,,5000");

                File.WriteAllText(filePath, template.ToString(), Encoding.UTF8);
                _dialogService.ShowMessage($"模板已保存到:\n{filePath}", "下载成功");
            }
            catch (Exception ex)
            {
                _dialogService.ShowMessage($"保存失败: {ex.Message}", "错误");
            }
        }

        [RelayCommand(CanExecute = nameof(HasDeviceSelected))]
        private void ImportTags()
        {
            string formatInfo =
                "请准备 CSV 文件（逗号分隔），格式要求如下：\n\n" +
                "标签名, NodeId, 数据类型, 单位, 采样间隔(ms)\n\n" +
                "示例：\n" +
                "温度, ns=2;s=Device1.Temperature, Float, °C, 1000\n" +
                "压力, ns=2;s=Device1.Pressure, Float, kPa, 1000\n" +
                "开关, ns=2;s=Device1.Switch, Bool, , 500\n\n" +
                "NodeId 支持多种格式：\n" +
                "• 标准格式: ns=2;s=Device1.Tag\n" +
                "• 简化格式: 2:Device1.Tag\n" +
                "• 数字标识: ns=2;i=1001\n\n" +
                "是否立即选择文件？";

            if (!_dialogService.ShowConfirm(formatInfo, "导入向导"))
                return;

            string filePath = _dialogService.ShowOpenFileDialog(
                "CSV 文件 (*.csv)|*.csv|文本文件 (*.txt)|*.txt");

            if (string.IsNullOrEmpty(filePath))
                return;

            int successCount = 0;
            int failCount = 0;
            var errors = new StringBuilder();

            try
            {
                var lines = File.ReadAllLines(filePath, Encoding.UTF8);

                foreach (var line in lines)
                {
                    if (string.IsNullOrWhiteSpace(line) ||
                        line.StartsWith("标签名") ||
                        line.StartsWith("TagName"))
                        continue;

                    try
                    {
                        var parts = line.Split(new[] { ',', '，' });
                        if (parts.Length < 3)
                            throw new Exception("列数不足");

                        var newTag = new TagConfiguration
                        {
                            DeviceId = SelectedDevice.DeviceId,
                            TagName = parts[0].Trim(),
                            TagPath = parts[1].Trim(),  // NodeId
                            DataType = parts[2].Trim(),
                            Unit = parts.Length > 3 ? parts[3].Trim() : "",
                            SamplingInterval = (parts.Length > 4 && int.TryParse(parts[4], out int interval))
                                ? interval : 1000,
                            IsMonitored = true,
                            NormalMin = 0,
                            NormalMax = 100
                        };

                        _db.AddTagConfiguration(newTag);
                        successCount++;
                    }
                    catch (Exception ex)
                    {
                        failCount++;
                        errors.AppendLine($"行 '{line}': {ex.Message}");
                    }
                }

                LoadTags();

                string message = $"导入完成!\n\n成功: {successCount} 个\n失败: {failCount} 个";
                if (failCount > 0)
                {
                    message += $"\n\n错误详情:\n{errors}";
                }

                _dialogService.ShowMessage(message, "导入结果");
            }
            catch (Exception ex)
            {
                _dialogService.ShowMessage($"导入失败: {ex.Message}", "错误");
            }
        }

        #endregion

        #region 辅助方法

        private void LoadDevices()
        {
            Devices.Clear();
            var devices = _db.GetAllDevices();
            foreach (var device in devices)
            {
                Devices.Add(device);
            }
        }

        partial void OnSelectedDeviceChanged(Device value)
        {
            LoadTags();
        }

        private void LoadTags()
        {
            Tags.Clear();
            if (SelectedDevice == null)
                return;

            var tags = _db.GetTagsByDevice(SelectedDevice.DeviceId);
            foreach (var tag in tags)
            {
                Tags.Add(tag);
            }
        }

        private Type GetTypeFromString(string dataType)
        {
            return dataType?.ToLower() switch
            {
                "bool" or "boolean" => typeof(bool),
                "int" or "int32" => typeof(int),
                "float" or "single" => typeof(float),
                "double" => typeof(double),
                "string" => typeof(string),
                _ => typeof(float)  // 默认类型
            };
        }

        #endregion
    }
}