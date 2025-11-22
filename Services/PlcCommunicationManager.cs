using System;
using OpcPlcConnector.Services.Communicators;

namespace OpcPlcConnector.Services
{
    public class PlcCommunicationManager : IDisposable
    {
        private IPlcCommunicator _currentCommunicator;
        private CommunicationMode _currentMode;

        public CommunicationMode CurrentMode => _currentMode;
        public bool IsConnected => _currentCommunicator?.IsConnected ?? false;
        public bool CanBrowse => _currentCommunicator?.CanBrowse ?? false;

        public event EventHandler<string> LogMessage;

        public PlcCommunicationManager()
        {
            // 默认初始化
            SetMode(CommunicationMode.OPC_DA);
        }

        public void SetMode(CommunicationMode mode)
        {
            if (_currentMode == mode && _currentCommunicator != null) return;

            if (_currentCommunicator != null)
            {
                try { Disconnect(); } catch { }
                _currentCommunicator.Dispose();
                _currentCommunicator = null;
            }

            _currentMode = mode;

            // 工厂模式创建实例
            _currentCommunicator = mode == CommunicationMode.OPC_DA
                ? (IPlcCommunicator)new OpcDaCommunicator()
                : (IPlcCommunicator)new LibPlcTagCommunicator();

            Log($"已切换模式为: {mode}");
        }

        public void Connect(string connectionString)
        {
            if (_currentCommunicator == null) throw new InvalidOperationException("未初始化通讯器");
            _currentCommunicator.Connect(connectionString);
            Log($"连接成功: {connectionString}");
        }

        public void Disconnect()
        {
            if (IsConnected)
            {
                _currentCommunicator?.Disconnect();
                Log("连接已断开");
            }
        }

        public object Read(string tagPath, Type dataType)
        {
            EnsureConnected();
            return _currentCommunicator.Read(tagPath, dataType);
        }

        public void Write(string tagPath, object value)
        {
            EnsureConnected();
            _currentCommunicator.Write(tagPath, value);
            Log($"写入成功: {tagPath} = {value}");
        }

        public void Subscribe(string tagPath, Type dataType, int updateRate, Action<TagValueEventArgs> callback)
        {
            EnsureConnected();
            _currentCommunicator.Subscribe(tagPath, dataType, updateRate, callback);
            Log($"已订阅: {tagPath} ({dataType.Name})");
        }

        public void Unsubscribe(string tagPath)
        {
            if (IsConnected)
            {
                _currentCommunicator.Unsubscribe(tagPath);
                Log($"取消订阅: {tagPath}");
            }
        }

        public BrowseResult[] Browse(string parentPath = null)
        {
            EnsureConnected();
            if (!CanBrowse) throw new NotSupportedException("当前模式不支持浏览");
            return _currentCommunicator.Browse(parentPath);
        }

        private void EnsureConnected()
        {
            if (!IsConnected) throw new InvalidOperationException("未连接到设备");
        }

        private void Log(string msg) => LogMessage?.Invoke(this, msg);

        public void Dispose() => _currentCommunicator?.Dispose();
    }
}