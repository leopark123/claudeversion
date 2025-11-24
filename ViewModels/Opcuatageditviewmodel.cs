using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using OpcPlcConnector.Models;
using OpcPlcConnector.Services;
using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;

namespace OpcPlcConnector.ViewModels
{
    /// <summary>
    /// OPC UA 标签编辑对话框 ViewModel
    /// </summary>
    public partial class OpcUaTagEditViewModel : ObservableObject
    {
        #region 私有字段

        private readonly TagConfiguration _tag;
        private readonly int _deviceId;
        private readonly PlcCommunicationManager _plc;

        #endregion

        #region 事件

        public event EventHandler SaveSuccess;

        #endregion

        #region 可观察属性

        [ObservableProperty]
        private string _tagName;

        [ObservableProperty]
        private string _tagPath;

        [ObservableProperty]
        private string _dataType = "Float";

        [ObservableProperty]
        private string _unit;

        [ObservableProperty]
        private bool _isMonitored = true;

        [ObservableProperty]
        private int _samplingInterval = 1000;

        [ObservableProperty]
        private double _normalMin = 0;

        [ObservableProperty]
        private double _normalMax = 100;

        [ObservableProperty]
        private double? _alarmHigh;

        [ObservableProperty]
        private double? _alarmLow;

        #endregion

        #region 构造函数

        public OpcUaTagEditViewModel(
            TagConfiguration tag,
            int deviceId,
            PlcCommunicationManager plc)
        {
            _tag = tag ?? throw new ArgumentNullException(nameof(tag));
            _deviceId = deviceId;
            _plc = plc ?? throw new ArgumentNullException(nameof(plc));

            LoadTagData();
        }

        #endregion

        #region 命令

        [RelayCommand]
        private void BrowseNodes()
        {
            if (_plc == null || !_plc.IsConnected)
            {
                System.Windows.MessageBox.Show(
                    "请先在主界面连接到 OPC UA 服务器",
                    "提示",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Information);
                return;
            }

            if (_plc.CurrentMode != CommunicationMode.OPC_UA)
            {
                System.Windows.MessageBox.Show(
                    "当前连接模式不是 OPC UA",
                    "提示",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }

            try
            {
                var nodes = _plc.Browse();

                if (nodes == null || nodes.Length == 0)
                {
                    System.Windows.MessageBox.Show(
                        "未找到可用节点",
                        "提示",
                        System.Windows.MessageBoxButton.OK,
                        System.Windows.MessageBoxImage.Information);
                    return;
                }

                // 创建浏览对话框
                var dialog = new Views.Dialogs.BrowseDialog ( _plc)
                {
                    Owner = System.Windows.Application.Current.MainWindow
                };

                if (dialog.ShowDialog() == true)
                {
                    TagPath = dialog.SelectedPath;
                }
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(
                    $"浏览节点失败:\n{ex.Message}",
                    "错误",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error);
            }
        }

        [RelayCommand]
        private void TestRead()
        {
            if (string.IsNullOrWhiteSpace(TagPath))
            {
                System.Windows.MessageBox.Show(
                    "请先输入 NodeId",
                    "提示",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }

            if (_plc == null || !_plc.IsConnected)
            {
                System.Windows.MessageBox.Show(
                    "请先在主界面连接到 OPC UA 服务器",
                    "提示",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Information);
                return;
            }

            if (_plc.CurrentMode != CommunicationMode.OPC_UA)
            {
                System.Windows.MessageBox.Show(
                    "当前连接模式不是 OPC UA",
                    "提示",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }

            try
            {
                Type type = GetTypeFromString(DataType);
                var value = _plc.Read(TagPath, type);

                System.Windows.MessageBox.Show(
                    $"✅ 读取成功!\n\n" +
                    $"NodeId: {TagPath}\n" +
                    $"值: {value} {Unit}",
                    "测试成功",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Information);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show(
                    $"❌ 读取失败\n\n{ex.Message}",
                    "测试失败",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Error);
            }
        }

        [RelayCommand]
        private void Save()
        {
            // 验证必填字段
            if (string.IsNullOrWhiteSpace(TagName))
            {
                System.Windows.MessageBox.Show(
                    "请输入标签名称",
                    "验证错误",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }

            if (string.IsNullOrWhiteSpace(TagPath))
            {
                System.Windows.MessageBox.Show(
                    "请输入 NodeId",
                    "验证错误",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }

            if (SamplingInterval < 100 || SamplingInterval > 60000)
            {
                System.Windows.MessageBox.Show(
                    "采样间隔必须在 100-60000 ms 之间",
                    "验证错误",
                    System.Windows.MessageBoxButton.OK,
                    System.Windows.MessageBoxImage.Warning);
                return;
            }

            // 保存数据
            SaveTagData();

            // 触发保存成功事件
            SaveSuccess?.Invoke(this, EventArgs.Empty);
        }

        #endregion

        #region 辅助方法

        private void LoadTagData()
        {
            TagName = _tag.TagName;
            TagPath = _tag.TagPath;
            DataType = string.IsNullOrEmpty(_tag.DataType) ? "Float" : _tag.DataType;
            Unit = _tag.Unit;
            IsMonitored = _tag.IsMonitored;
            SamplingInterval = _tag.SamplingInterval;
            NormalMin = _tag.NormalMin;
            NormalMax = _tag.NormalMax;
           // AlarmHigh = _tag.AlarmHigh;
           // AlarmLow = _tag.AlarmLow;
        }

        private void SaveTagData()
        {
            _tag.DeviceId = _deviceId;
            _tag.TagName = TagName?.Trim();
            _tag.TagPath = TagPath?.Trim();
            _tag.DataType = DataType;
            _tag.Unit = Unit?.Trim();
            _tag.IsMonitored = IsMonitored;
            _tag.SamplingInterval = SamplingInterval;
            _tag.NormalMin = NormalMin;
            _tag.NormalMax = NormalMax;
            _tag.WarningMax = AlarmHigh ?? 0; 
            _tag.WarningMin = AlarmLow ?? 0;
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
                _ => typeof(float)
            };
        }

        #endregion
    }
}