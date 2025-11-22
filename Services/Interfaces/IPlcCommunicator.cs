using System;

namespace OpcPlcConnector.Services
{
    public enum CommunicationMode
    {
        OPC_DA,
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

        void Subscribe(string tagPath, Type dataType, int updateRate, Action<TagValueEventArgs> callback);
        void Unsubscribe(string tagPath);

        bool CanBrowse { get; }
        BrowseResult[] Browse(string parentPath = null);
    }
}