using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Text;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpcPlcConnector.Models;
using OpcPlcConnector.Services;

namespace OpcPlcConnector.ViewModels
{
    /// <summary>
    /// LibPlcTag 配置窗口视图模型 - 使用 CommunityToolkit.Mvvm 优化
    /// </summary>
    public partial class LibPlcTagConfigViewModel : ObservableObject
    {
        #region 依赖注入的服务

        private readonly DatabaseManager _db;
        private readonly PlcCommunicationManager _plc;
        private readonly IDialogService _dialogService;

        #endregion

        #region 集合属性

        public ObservableCollection<Device> Devices { get; } = new();
        public ObservableCollection<LibPlcTagConfiguration> Tags { get; } = new();
        public ObservableCollection<string> Logs { get; } = new();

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
        [NotifyPropertyChangedFor(nameof(HasTagSelected))]
        [NotifyCanExecuteChangedFor(nameof(EditTagCommand))]
        [NotifyCanExecuteChangedFor(nameof(DeleteTagCommand))]
        [NotifyCanExecuteChangedFor(nameof(TestTagCommand))]
        private LibPlcTagConfiguration _selectedTag;

        #endregion

        #region 计算属性

        public bool HasDeviceSelected => SelectedDevice != null;
        public bool HasTagSelected => SelectedTag != null;

        #endregion

        #region 构造函数

        public LibPlcTagConfigViewModel(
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
                Status = DeviceStatus.Normal,
                DeviceType = "Allen-Bradley PLC"
            };

            if (_dialogService.ShowDeviceEditDialog(newDevice))
            {
                _db.AddDevice(newDevice);
                LoadDevices();
                AddLog($"添加设备: {newDevice.DeviceName}");
            }
        }

        [RelayCommand(CanExecute = nameof(HasDeviceSelected))]
        private void EditDevice()
        {
            if (_dialogService.ShowDeviceEditDialog(SelectedDevice))
            {
                _db.UpdateDevice(SelectedDevice);
                LoadDevices();
                AddLog($"更新设备: {SelectedDevice.DeviceName}");
            }
        }

        [RelayCommand(CanExecute = nameof(HasDeviceSelected))]
        private void DeleteDevice()
        {
            if (_dialogService.ShowConfirm(
                $"确定删除设备 '{SelectedDevice.DeviceName}' 吗?\n\n这将同时删除该设备的所有标签配置。",
                "删除确认"))
            {
                string deviceName = SelectedDevice.DeviceName;
                _db.DeleteDevice(SelectedDevice.DeviceId);
                LoadDevices();
                Tags.Clear();
                AddLog($"删除设备: {deviceName}");
            }
        }

        [RelayCommand(CanExecute = nameof(HasDeviceSelected))]
        private void AddTag()
        {
            var newTag = new LibPlcTagConfiguration
            {
                DeviceId = SelectedDevice.DeviceId,
                Scope = PlcTagScope.Controller,
                DataType = PlcTagDataType.DINT,
                IsMonitored = true,
                SamplingInterval = 1000,
                NormalMin = 0,
                NormalMax = 100,
                CreatedAt = DateTime.Now
            };

            var dlg = new Views.Dialogs.LibPlcTagEditDialog(newTag, _plc);
            if (dlg.ShowDialog() == true)
            {
                _db.AddLibPlcTag(newTag);
                LoadTags();
                AddLog($"添加标签: {newTag.TagName}");
            }
        }

        [RelayCommand(CanExecute = nameof(HasTagSelected))]
        private void EditTag()
        {
            var dlg = new Views.Dialogs.LibPlcTagEditDialog(SelectedTag, _plc);
            if (dlg.ShowDialog() == true)
            {
                _db.UpdateLibPlcTag(SelectedTag);
                LoadTags();
                AddLog($"更新标签: {SelectedTag.TagName}");
            }
        }

        [RelayCommand(CanExecute = nameof(HasTagSelected))]
        private void DeleteTag()
        {
            if (_dialogService.ShowConfirm(
                $"确定删除标签 '{SelectedTag.TagName}' 吗?",
                "删除确认"))
            {
                string tagName = SelectedTag.TagName;
                _db.DeleteLibPlcTag(SelectedTag.TagId);
                LoadTags();
                AddLog($"删除标签: {tagName}");
            }
        }

        [RelayCommand(CanExecute = nameof(HasTagSelected))]
        private void TestTag()
        {
            if (!_plc.IsConnected)
            {
                _dialogService.ShowMessage("请先连接到PLC", "提示");
                return;
            }

            if (_plc.CurrentMode != CommunicationMode.LibPlcTag)
            {
                _dialogService.ShowMessage("当前连接模式不是 LibPlcTag，无法测试", "模式错误");
                return;
            }

            try
            {
                AddLog($"测试: {SelectedTag.GetFullPath()}");
                var value = _plc.Read(SelectedTag.GetFullPath(), SelectedTag.GetDotNetType());

                SelectedTag.LastTestedAt = DateTime.Now;
                SelectedTag.TestSuccess = true;
                _db.UpdateLibPlcTag(SelectedTag);

                AddLog($"✅ 成功: {value} {SelectedTag.Unit}");
                _dialogService.ShowMessage(
                    $"读取成功!\n\n" +
                    $"路径: {SelectedTag.GetFullPath()}\n" +
                    $"值: {value} {SelectedTag.Unit}",
                    "测试成功");
            }
            catch (Exception ex)
            {
                SelectedTag.LastTestedAt = DateTime.Now;
                SelectedTag.TestSuccess = false;
                _db.UpdateLibPlcTag(SelectedTag);

                AddLog($"❌ 失败: {ex.Message}");
                _dialogService.ShowMessage(
                    $"读取失败:\n\n{ex.Message}",
                    "测试失败");
            }
        }

        [RelayCommand(CanExecute = nameof(HasDeviceSelected))]
        private void ImportTags()
        {
            string formatInfo =
                "请准备 CSV 文件，格式要求如下：\n\n" +
                "标签名, 路径, 作用域(C/P), 程序名(可选), 类型, 单位\n\n" +
                "说明：\n" +
                "- 作用域: C=Controller(全局), P=Program(程序)\n" +
                "- 类型: DINT, REAL, BOOL, INT...\n\n" +
                "示例：\n" +
                "电机启动, Start_Btn, C, , BOOL, \n" +
                "运行速度, Speed, P, MainProg, REAL, rpm";

            if (!_dialogService.ShowConfirm(formatInfo, "导入向导"))
                return;

            string filePath = _dialogService.ShowOpenFileDialog(
                "CSV 文件 (*.csv)|*.csv|所有文件 (*.*)|*.*");

            if (string.IsNullOrEmpty(filePath))
                return;

            int success = 0, fail = 0;
            var errs = new StringBuilder();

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
                        var p = line.Split(new[] { ',', '，' });
                        if (p.Length < 3)
                            throw new Exception("列数不足");

                        string scopeStr = p[2].Trim().ToUpper();
                        PlcTagScope scope = (scopeStr.StartsWith("P") || scopeStr.Contains("PROG"))
                            ? PlcTagScope.Program : PlcTagScope.Controller;

                        var newTag = new LibPlcTagConfiguration
                        {
                            DeviceId = SelectedDevice.DeviceId,
                            TagName = p[0].Trim(),
                            TagPath = p[1].Trim(),
                            Scope = scope,
                            ProgramName = (scope == PlcTagScope.Program && p.Length > 3)
                                ? p[3].Trim() : null,
                            DataType = p.Length > 4 &&
                                Enum.TryParse<PlcTagDataType>(p[4].Trim(), true, out var dt)
                                ? dt : PlcTagDataType.DINT,
                            Unit = p.Length > 5 ? p[5].Trim() : "",
                            IsMonitored = true,
                            SamplingInterval = 1000,
                            CreatedAt = DateTime.Now
                        };

                        _db.AddLibPlcTag(newTag);
                        success++;
                    }
                    catch (Exception ex)
                    {
                        fail++;
                        if (fail <= 5)
                            errs.AppendLine($"行 '{line}': {ex.Message}");
                    }
                }

                LoadTags();

                string msg = $"导入完成！\n\n成功: {success}\n失败: {fail}";
                if (fail > 0)
                    msg += $"\n\n详情:\n{errs}";

                _dialogService.ShowMessage(msg, "结果");
                AddLog($"导入完成: 成功 {success}, 失败 {fail}");
            }
            catch (Exception ex)
            {
                _dialogService.ShowMessage($"文件错误: {ex.Message}", "错误");
                AddLog($"导入失败: {ex.Message}");
            }
        }

        [RelayCommand]
        private void DownloadTemplate()
        {
            string filePath = _dialogService.ShowSaveFileDialog(
                "CSV 文件 (*.csv)|*.csv",
                "AB_PLC_导入模板.csv");

            if (string.IsNullOrEmpty(filePath))
                return;

            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("标签名,路径,作用域(C/P),程序名(可选),类型,单位");
                sb.AppendLine("电机启动,Start_Btn,C,,BOOL,");
                sb.AppendLine("运行速度,Motor_Speed,P,MainProgram,REAL,rpm");
                sb.AppendLine("产品计数,Product_Count,C,,DINT,pcs");

                File.WriteAllText(filePath, sb.ToString(), Encoding.UTF8);

                _dialogService.ShowMessage(
                    $"模板已保存到:\n{filePath}",
                    "保存成功");

                AddLog($"模板已下载: {filePath}");
            }
            catch (Exception ex)
            {
                _dialogService.ShowMessage($"保存失败: {ex.Message}", "错误");
                AddLog($"模板下载失败: {ex.Message}");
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

            foreach (var t in _db.GetLibPlcTags(SelectedDevice.DeviceId))
            {
                Tags.Add(t);
            }

            AddLog($"已加载 {Tags.Count} 个标签");
        }

        private void AddLog(string msg)
        {
            Logs.Add($"[{DateTime.Now:HH:mm:ss}] {msg}");
            if (Logs.Count > 100)
                Logs.RemoveAt(0);
        }

        #endregion
    }
}