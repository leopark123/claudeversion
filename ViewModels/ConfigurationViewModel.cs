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
    /// OPC DA 配置窗口视图模型 - 使用 CommunityToolkit.Mvvm 优化
    /// </summary>
    public partial class ConfigurationViewModel : ObservableObject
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

        public ConfigurationViewModel(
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

        #region 命令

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

        [RelayCommand(CanExecute = nameof(HasDeviceSelected))]
        private void AddTag()
        {
            var newTag = new TagConfiguration
            {
                DeviceId = SelectedDevice.DeviceId,
                IsMonitored = true,
                SamplingInterval = 1000
            };

            if (_dialogService.ShowTagEditDialog(newTag, SelectedDevice.DeviceId, _plc))
            {
                _db.AddTagConfiguration(newTag);
                LoadTags();
            }
        }

        [RelayCommand(CanExecute = nameof(CanEditTag))]
        private void EditTag()
        {
            if (_dialogService.ShowTagEditDialog(SelectedTag, SelectedDevice.DeviceId, _plc))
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
                _dialogService.ShowMessage("请先在主界面连接到 OPC Server", "提示");
                return;
            }

            if (_plc.CurrentMode != CommunicationMode.OPC_DA)
            {
                _dialogService.ShowMessage("当前连接模式不是 OPC DA，无法测试", "模式错误");
                return;
            }

            try
            {
                Type type = GetTypeFromString(SelectedTag.DataType);
                var value = _plc.Read(SelectedTag.TagPath, type);

                _dialogService.ShowMessage(
                    $"✅ 读取成功!\n\n" +
                    $"标签: {SelectedTag.TagName}\n" +
                    $"路径: {SelectedTag.TagPath}\n" +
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

        [RelayCommand(CanExecute = nameof(HasDeviceSelected))]
        private void ImportTags()
        {
            string formatInfo =
                "请准备 CSV 文件（逗号分隔），格式要求如下：\n\n" +
                "标签名, OPC路径, 数据类型, 单位, 采样间隔(ms)\n\n" +
                "示例：\n" +
                "电压, Channel1.Device1.Voltage, Float, V, 1000\n" +
                "开关, Channel1.Device1.Switch, Bool, , 500\n\n" +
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
                            TagPath = parts[1].Trim(),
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
                        if (failCount <= 5)
                            errors.AppendLine($"行 '{line}': {ex.Message}");
                    }
                }

                LoadTags();

                string resultMsg = $"导入完成！\n\n成功: {successCount}\n失败: {failCount}";
                if (failCount > 0)
                    resultMsg += $"\n\n部分错误详情:\n{errors}";

                _dialogService.ShowMessage(resultMsg, "导入结果");
            }
            catch (Exception ex)
            {
                _dialogService.ShowMessage($"读取文件失败: {ex.Message}", "错误");
            }
        }

        [RelayCommand]
        private void DownloadTemplate()
        {
            string filePath = _dialogService.ShowSaveFileDialog(
                "CSV 文件 (*.csv)|*.csv",
                "OPC_DA_导入模板.csv");

            if (string.IsNullOrEmpty(filePath))
                return;

            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("标签名,OPC路径,数据类型,单位,采样间隔(ms)");
                sb.AppendLine("示例电压,Channel1.Device1.Voltage,Float,V,1000");
                sb.AppendLine("示例开关,Channel1.Device1.StartBtn,Bool,,500");
                sb.AppendLine("示例计数,Channel1.Device1.Count,Int32,个,1000");

                File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);

                _dialogService.ShowMessage(
                    $"模板已保存到:\n{filePath}",
                    "保存成功");
            }
            catch (Exception ex)
            {
                _dialogService.ShowMessage($"保存失败: {ex.Message}", "错误");
            }
        }

        #endregion

        #region 属性变化处理

        partial void OnSelectedDeviceChanged(Device value)
        {
            LoadTags();
        }

        #endregion

        #region 私有方法

        private void LoadDevices()
        {
            Devices.Clear();
            foreach (var d in _db.GetAllDevices())
            {
                Devices.Add(d);
            }
        }

        private void LoadTags()
        {
            Tags.Clear();
            if (SelectedDevice == null) return;

            foreach (var t in _db.GetTagsByDevice(SelectedDevice.DeviceId))
            {
                Tags.Add(t);
            }
        }

        private Type GetTypeFromString(string typeStr)
        {
            return typeStr switch
            {
                "Float" => typeof(float),
                "Double" => typeof(double),
                "Bool" => typeof(bool),
                "String" => typeof(string),
                "Int16" => typeof(short),
                _ => typeof(int)
            };
        }

        #endregion
    }
}