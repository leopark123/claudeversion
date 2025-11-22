using System;
using System.Collections.Generic;
using System.Threading;
using libplctag;
using libplctag.DataTypes;

namespace OpcPlcConnector.Services.Communicators
{
    public class LibPlcTagCommunicator : IPlcCommunicator
    {
        private string _gateway;
        private string _path;
        private PlcType _plcType;
        private Protocol _protocol;
        private Dictionary<string, object> _tagCache = new Dictionary<string, object>();
        private Dictionary<string, Timer> _subscriptions = new Dictionary<string, Timer>();
        private bool _isConnected;

        public bool IsConnected => _isConnected;
        public bool CanBrowse => false;

        public void Connect(string connectionString)
        {
            var parts = connectionString.Split('|'); // Format: IP|Path|Type|Proto
            if (parts.Length < 4) throw new ArgumentException("连接字符串格式错误");
            _gateway = parts[0]; _path = parts[1];
            _plcType = Enum.TryParse(parts[2], true, out PlcType t) ? t : PlcType.ControlLogix;
            _protocol = Enum.TryParse(parts[3], true, out Protocol p) ? p : Protocol.ab_eip;
            _isConnected = true;
        }

        public void Disconnect()
        {
            if (!_isConnected) return;
            foreach (var t in _subscriptions.Values) t.Dispose();
            _subscriptions.Clear();
            foreach (var t in _tagCache.Values) (t as IDisposable)?.Dispose();
            _tagCache.Clear();
            _isConnected = false;
        }

        public object Read(string tagPath, Type dataType)
        {
            if (dataType == typeof(int)) return ReadT<DintPlcMapper, int>(tagPath);
            if (dataType == typeof(float)) return ReadT<RealPlcMapper, float>(tagPath);
            if (dataType == typeof(bool)) return ReadT<BoolPlcMapper, bool>(tagPath);
            throw new NotSupportedException("类型不支持");
        }

        private V ReadT<M, V>(string path) where M : IPlcMapper<V>, new() where V : struct
        {
            var tag = GetTag<M, V>(path);
            tag.Read();
            return tag.Value;
        }

        public void Write(string tagPath, object value)
        {
            if (value is int i) WriteT<DintPlcMapper, int>(tagPath, i);
            else if (value is float f) WriteT<RealPlcMapper, float>(tagPath, f);
            else if (value is bool b) WriteT<BoolPlcMapper, bool>(tagPath, b);
            else throw new NotSupportedException("类型不支持");
        }

        private void WriteT<M, V>(string path, V val) where M : IPlcMapper<V>, new() where V : struct
        {
            var tag = GetTag<M, V>(path);
            tag.Value = val;
            tag.Write();
        }

        public void Subscribe(string tagPath, Type dataType, int rate, Action<TagValueEventArgs> cb)
        {
            if (_subscriptions.ContainsKey(tagPath)) return;
            object last = null;
            var timer = new Timer(_ => {
                try
                {
                    object val = Read(tagPath, dataType);
                    if (!Equals(val, last))
                    {
                        last = val;
                        cb?.Invoke(new TagValueEventArgs { TagName = tagPath, Value = val, Timestamp = DateTime.Now, Quality = "Good" });
                    }
                }
                catch { /* Ignore polling errors */ }
            }, null, 0, rate);
            _subscriptions[tagPath] = timer;
        }

        public void Unsubscribe(string tagPath)
        {
            if (_subscriptions.TryGetValue(tagPath, out var t)) { t.Dispose(); _subscriptions.Remove(tagPath); }
        }

        public BrowseResult[] Browse(string parentPath = null) => throw new NotSupportedException();

        private Tag<M, V> GetTag<M, V>(string name) where M : IPlcMapper<V>, new() where V : struct
        {
            string key = $"{name}_{typeof(V).Name}";
            if (_tagCache.TryGetValue(key, out var cached)) return (Tag<M, V>)cached;
            var tag = new Tag<M, V> { Gateway = _gateway, Path = _path, PlcType = _plcType, Protocol = _protocol, Name = name, Timeout = TimeSpan.FromSeconds(1) };
            tag.Initialize();
            _tagCache[key] = tag;
            return tag;
        }

        public void Dispose() => Disconnect();
    }
}