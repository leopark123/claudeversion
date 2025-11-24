using System;
using System.Collections.Generic;
using Opc.Da;
using System.Threading.Tasks;
using System.Linq; // 必须引用 Linq


namespace OpcPlcConnector.Services.Communicators
{
    public class OpcDaCommunicator : IPlcCommunicator
    {
        private OpcDaClient _client;
        private Dictionary<string, Subscription> _subscriptions;
        private bool _isConnected;

        public bool IsConnected => _isConnected;
        public bool CanBrowse => true;

        public OpcDaCommunicator()
        {
            _client = new OpcDaClient();
            _subscriptions = new Dictionary<string, Subscription>();
        }

        public void Connect(string connectionString)
        {
            _client.Connect(connectionString);
            _isConnected = true;
        }

        public void Disconnect()
        {
            if (!_isConnected) return;
            foreach (var sub in _subscriptions.Values) sub.Dispose();
            _subscriptions.Clear();
            _client.Disconnect();
            _isConnected = false;
        }

        public object Read(string tagPath, Type dataType)
        {
            var item = new Item { ItemName = tagPath };
            var results = _client.Read(new[] { item });
            if (results[0].ResultID.Succeeded()) return results[0].Value;
            throw new Exception($"读取失败: {results[0].ResultID}");
        }

        public void Write(string tagPath, object value)
        {
            var val = new ItemValue { ItemName = tagPath, Value = value };
            var results = _client.Write(new[] { val });
            if (!results[0].ResultID.Succeeded()) throw new Exception("写入失败");
        }

        // 【新增】实现批量读取 - 真正的性能优化点
        public Dictionary<string, object> ReadMultiple(Dictionary<string, Type> tags)
        {
            if (!_isConnected) throw new InvalidOperationException("未连接");
            if (tags == null || tags.Count == 0) return new Dictionary<string, object>();

            // 1. 构建 OPC Item 数组 (一次性打包)
            Item[] items = tags.Select(t => new Item { ItemName = t.Key }).ToArray();

            // 2. 发送单次网络请求 (Batch Read)
            ItemValueResult[] results = _client.Read(items);

            // 3. 解析结果
            var resultDict = new Dictionary<string, object>();
            foreach (var res in results)
            {
                // 如果读取成功，存入值；失败则存入 null 或处理异常
                if (res.ResultID.Succeeded())
                {
                    resultDict[res.ItemName] = res.Value;
                }
                else
                {
                    // 也可以选择记录错误日志
                    resultDict[res.ItemName] = null;
                }
            }
            return resultDict;
        }
        public void Subscribe(string tagPath, Type dataType, int updateRate, Action<TagValueEventArgs> callback)
        {
            if (_subscriptions.ContainsKey(tagPath)) return;
            var item = new Item { ItemName = tagPath };
            var sub = _client.CreateSubscription(Guid.NewGuid().ToString(), new[] { item }, updateRate,
                (handle, requestHandle, values) =>
                {
                    foreach (var v in values)
                        callback?.Invoke(new TagValueEventArgs { TagName = v.ItemName, Value = v.Value, Timestamp = v.Timestamp, Quality = v.Quality.ToString() });
                });
            _subscriptions[tagPath] = sub;
        }

        public void Unsubscribe(string tagPath)
        {
            if (_subscriptions.TryGetValue(tagPath, out var sub))
            {
                sub.Dispose();
                _subscriptions.Remove(tagPath);
            }
        }

        public BrowseResult[] Browse(string parentPath = null)
        {
            var filters = new BrowseFilters { BrowseFilter = browseFilter.all, ReturnAllProperties = false, ReturnPropertyValues = false };
            var elements = _client.Browse(parentPath, filters);
            return Array.ConvertAll(elements, e => new BrowseResult
            {
                Name = e.Name,
                FullPath = e.ItemName ?? e.ItemPath,
                HasChildren = e.HasChildren,
                IsReadable = e.IsItem
            });
        }

        public void Dispose() => Disconnect();
    }
}