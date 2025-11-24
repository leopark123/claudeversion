using System;
using System.Collections.Generic; // 添加引用
namespace OpcPlcConnector.Services
{
    public enum CommunicationMode
    {
        OPC_DA,
        OPC_UA,
        LibPlcTag
    }

    public class TagValueEventArgs : EventArgs
    {
        public string TagName { get; set; }
        public object Value { get; set; }
        public DateTime Timestamp { get; set; }
        public string Quality { get; set; }
    }

    public class BrowseResult
    {
        public string Name { get; set; }
        public string FullPath { get; set; }
        public bool HasChildren { get; set; }
        public bool IsReadable { get; set; }
    }

    public interface IPlcCommunicator : IDisposable
    {
        void Connect(string connectionString);
        void Disconnect();
        bool IsConnected { get; }

        object Read(string tagPath, Type dataType);
        void Write(string tagPath, object value);
        // 【新增】批量读取接口
        // Key: 标签路径, Value: 目标数据类型
        // 返回字典: Key: 标签路径, Value: 读取到的值
        Dictionary<string, object> ReadMultiple(Dictionary<string, Type> tags);

        void Subscribe(string tagPath, Type dataType, int updateRate, Action<TagValueEventArgs> callback);
        void Unsubscribe(string tagPath);

        bool CanBrowse { get; }
        BrowseResult[] Browse(string parentPath = null);
    }
}