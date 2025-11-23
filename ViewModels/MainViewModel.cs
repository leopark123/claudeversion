using System;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Threading; // 用于 Dispatcher
using OpcPlcConnector.Core;
using OpcPlcConnector.Models;
using OpcPlcConnector.Services;

namespace OpcPlcConnector.ViewModels
{
    public class MainViewModel : ObservableObject
    {
        private readonly PlcCommunicationManager _plcManager;
        private readonly DatabaseManager _dbManager;
        private readonly DataCollectionService _collectionService;
        private readonly IDialogService _dialogService;
        

        // --- 构造函数 (依赖注入) ---
        public MainViewModel(PlcCommunicationManager plc, DatabaseManager db, DataCollectionService collection, IDialogService dialog)
        {
            _plcManager = plc;
            _dbManager = db;
            _collectionService = collection;
            _dialogService = dialog;

            // 初始化命令
            ConnectCommand = new RelayCommand(ExecuteConnect);
            ReadCommand = new RelayCommand(ExecuteRead, _ => IsConnected);
            WriteCommand = new RelayCommand(ExecuteWrite, _ => IsConnected);
            SubscribeCommand = new RelayCommand(ExecuteSubscribe, _ => IsConnected);
            UnsubscribeCommand = new RelayCommand(ExecuteUnsubscribe, _ => IsConnected);

            OpenConfigCommand = new RelayCommand(_ => _dialogService.ShowConfigurationWindow());
            OpenAnalysisCommand = new RelayCommand(_ => _dialogService.ShowAnalysisWindow());

            StartCollectionCommand = new RelayCommand(ExecuteStartCollection, _ => IsConnected);
            StopCollectionCommand = new RelayCommand(ExecuteStopCollection);
            ClearLogCommand = new RelayCommand(_ => Logs.Clear());

            // 订阅服务层事件
            _plcManager.LogMessage += OnLogMessage;
            _dbManager.LogMessage += OnLogMessage;
            _collectionService.LogMessage += OnLogMessage;
            _collectionService.AlarmTriggered += OnAlarmTriggered;
        }


        

        // --- 界面状态属性 ---
        private string _connectionStatus = "就绪";
        public string ConnectionStatus
        {
            get => _connectionStatus;
            set => SetProperty(ref _connectionStatus, value);
        }

        private bool _isConnected;
        public bool IsConnected
        {
            get => _isConnected;
            set
            {
                if (SetProperty(ref _isConnected, value))
                {
                    ConnectBtnText = value ? "断开" : "连接";
                    // 刷新命令可用性
                    ReadCommand.RaiseCanExecuteChanged();
                    WriteCommand.RaiseCanExecuteChanged();
                    SubscribeCommand.RaiseCanExecuteChanged();
                    StartCollectionCommand.RaiseCanExecuteChanged();
                }
            }
        }

        private string _connectBtnText = "连接";
        public string ConnectBtnText
        {
            get => _connectBtnText;
            set => SetProperty(ref _connectBtnText, value);
        }

        // --- 模式切换 ---
        private bool _isOpcMode = true;
        public bool IsOpcMode
        {
            get => _isOpcMode;
            set
            {
                if (SetProperty(ref _isOpcMode, value))
                {
                    _plcManager.SetMode(value ? CommunicationMode.OPC_DA : CommunicationMode.LibPlcTag);
                    OnPropertyChanged(nameof(IsConfigVisible_Opc));
                    OnPropertyChanged(nameof(IsConfigVisible_Eip));
                }
            }
        }
        public bool IsConfigVisible_Opc => IsOpcMode;
        public bool IsConfigVisible_Eip => !IsOpcMode;

        // --- 输入参数绑定 ---
        public string OpcServerUrl { get; set; } = "opcda://localhost/RSLinx OPC Server";
        public string EipIp { get; set; } = "127.0.0.1";
        public string EipPath { get; set; } = "1,0";
        public int EipPlcTypeIndex { get; set; } = 0; // 0:ControlLogix, 1:Micro800
        public int EipProtocolIndex { get; set; } = 0; // 0:EIP, 1:Modbus

        public string TagPath { get; set; } = "TestTag";
        public int DataTypeIndex { get; set; } = 0;
        public string WriteValue { get; set; }
        public string UpdateRate { get; set; } = "1000";

        // --- 集合数据 ---
        public ObservableCollection<string> Logs { get; } = new ObservableCollection<string>();
        public ObservableCollection<string> Subscriptions { get; } = new ObservableCollection<string>();

        // --- 命令定义 ---
        public RelayCommand ConnectCommand { get; }
        public RelayCommand ReadCommand { get; }
        public RelayCommand WriteCommand { get; }
        public RelayCommand SubscribeCommand { get; }
        public RelayCommand UnsubscribeCommand { get; }
        public RelayCommand OpenConfigCommand { get; }
        public RelayCommand OpenAnalysisCommand { get; }
        public RelayCommand StartCollectionCommand { get; }
        public RelayCommand StopCollectionCommand { get; }
        public RelayCommand ClearLogCommand { get; }

        // --- 业务逻辑实现 ---
        private void ExecuteConnect(object obj)
        {
            try
            {
                if (!IsConnected)
                {
                    string connStr = IsOpcMode ? OpcServerUrl :
                        $"{EipIp}|{EipPath}|{(EipPlcTypeIndex == 0 ? "ControlLogix" : "Micro800")}|{(EipProtocolIndex == 0 ? "ab_eip" : "modbus_tcp")}";
                    _plcManager.Connect(connStr);
                    IsConnected = true;
                    ConnectionStatus = "已连接";
                }
                else
                {
                    _plcManager.Disconnect();
                    IsConnected = false;
                    ConnectionStatus = "已断开";
                    Subscriptions.Clear();
                }
            }
            catch (Exception ex)
            {
                AddLog($"连接错误: {ex.Message}");
                _dialogService.ShowMessage($"连接失败: {ex.Message}", "错误");
            }
        }

        private void ExecuteRead(object obj)
        {
            try
            {
                var type = GetDataType(DataTypeIndex);
                var val = _plcManager.Read(TagPath, type);
                AddLog($"读取成功: {TagPath} = {val}");
            }
            catch (Exception ex) { AddLog($"读取失败: {ex.Message}"); }
        }

        private void ExecuteWrite(object obj)
        {
            try
            {
                var type = GetDataType(DataTypeIndex);
                var val = Convert.ChangeType(WriteValue, type);
                _plcManager.Write(TagPath, val);
                AddLog($"写入命令已发送: {TagPath} = {val}");
            }
            catch (Exception ex) { AddLog($"写入失败: {ex.Message}"); }
        }

        private void ExecuteSubscribe(object obj)
        {
            if (int.TryParse(UpdateRate, out int rate))
            {
                var type = GetDataType(DataTypeIndex);
                _plcManager.Subscribe(TagPath, type, rate, (args) =>
                {
                    AddLog($"[推送] {args.TagName}: {args.Value} ({args.Quality})");
                });
                Subscriptions.Add($"{TagPath} ({type.Name}, {rate}ms)");
            }
        }

        private void ExecuteUnsubscribe(object obj)
        {
            _plcManager.Unsubscribe(TagPath);
            for (int i = Subscriptions.Count - 1; i >= 0; i--)
            {
                if (Subscriptions[i].Contains(TagPath)) Subscriptions.RemoveAt(i);
            }
            AddLog($"已取消订阅: {TagPath}");
        }

        private void ExecuteStartCollection(object obj)
        {
            var tags = new System.Collections.Generic.List<TagConfiguration>();
            foreach (var device in _dbManager.GetAllDevices())
            {
                tags.AddRange(_dbManager.GetTagsByDevice(device.DeviceId));
            }

            if (tags.Count > 0)
            {
                _collectionService.Start(tags);
                AddLog($"开始采集 {tags.Count} 个标签");
            }
            else
            {
                _dialogService.ShowMessage("数据库中没有可监控的标签，请先配置。", "提示");
            }
        }

        private void ExecuteStopCollection(object obj)
        {
            _collectionService.Stop();
            AddLog("数据采集已停止");
        }

        private void OnLogMessage(object sender, string msg) => AddLog(msg);
        private void OnAlarmTriggered(object sender, AlarmRecord alarm) => AddLog($"🚨 [{alarm.AlarmLevel}] {alarm.Message}");

        private void AddLog(string msg)
        {
            Application.Current.Dispatcher.Invoke(() =>
            {
                Logs.Add($"[{DateTime.Now:HH:mm:ss}] {msg}");
                if (Logs.Count > 500) Logs.RemoveAt(0);
            });
        }

        private Type GetDataType(int index) => index switch
        {
            0 => typeof(int),
            1 => typeof(float),
            2 => typeof(bool),
            3 => typeof(short),
            4 => typeof(double),
            _ => typeof(int)
        };


    }
}