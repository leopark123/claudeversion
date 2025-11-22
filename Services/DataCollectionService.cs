using System;
using System.Collections.Generic;
using System.Threading;
using OpcPlcConnector.Models;

namespace OpcPlcConnector.Services
{
    public class DataCollectionService : IDisposable
    {
        private readonly PlcCommunicationManager _plc;
        private readonly DatabaseManager _db;
        private readonly Dictionary<int, Timer> _timers = new Dictionary<int, Timer>();
        private bool _isRunning;

        public event EventHandler<string> LogMessage;
        public event EventHandler<AlarmRecord> AlarmTriggered;

        public DataCollectionService(PlcCommunicationManager plc, DatabaseManager db)
        {
            _plc = plc;
            _db = db;
        }

        public void Start(List<TagConfiguration> tags)
        {
            if (_isRunning) return;
            _isRunning = true;
            Log("采集服务已启动");

            foreach (var tag in tags)
            {
                if (tag.IsMonitored && !_timers.ContainsKey(tag.TagId))
                {
                    var timer = new Timer(_ => CollectTask(tag), null, 0, tag.SamplingInterval);
                    _timers[tag.TagId] = timer;
                }
            }
        }

        public void Stop()
        {
            _isRunning = false;
            foreach (var t in _timers.Values) t.Dispose();
            _timers.Clear();
            Log("采集服务已停止");
        }

        private void CollectTask(TagConfiguration tag)
        {
            try
            {
                if (!_plc.IsConnected) return;

                Type type = tag.DataType == "Float" ? typeof(float) : typeof(int); // 简化处理
                object val = _plc.Read(tag.TagPath, type);
                double numVal = Convert.ToDouble(val);

                _db.InsertHistoricalData(tag.TagId, numVal, "Good");
                CheckAlarm(tag, numVal);
            }
            catch (Exception ex)
            {
                Log($"采集错误 [{tag.TagName}]: {ex.Message}");
            }
        }

        private void CheckAlarm(TagConfiguration tag, double val)
        {
            if (val > tag.CriticalMax || val < tag.CriticalMin)
            {
                var alarm = new AlarmRecord
                {
                    TagId = tag.TagId,
                    DeviceId = tag.DeviceId,
                    AlarmLevel = "Critical",
                    AlarmType = "Threshold",
                    Message = $"{tag.TagName} 值 {val} 超出临界范围",
                    Value = val,
                    Threshold = tag.CriticalMax,
                    OccurredAt = DateTime.Now,
                    Status = "Active"
                };
                _db.InsertAlarm(alarm);
                AlarmTriggered?.Invoke(this, alarm);
            }
        }

        private void Log(string msg) => LogMessage?.Invoke(this, msg);
        public void Dispose() => Stop();
    }
}