using System;
using System.Text.Json;
using System.Text.Json.Serialization;
using OpcPlcConnector.Models;
using OpcPlcConnector.Services;

namespace OpcPlcConnector.Services
{
    /// <summary>
    /// MQTT 数据上报 JSON 模型
    /// 标准格式用于北向数据上报
    /// </summary>
    public class MqttDataPayload
    {
        /// <summary>
        /// 标签名称
        /// </summary>
        [JsonPropertyName("tagName")]
        public string TagName { get; set; }

        /// <summary>
        /// 采集值
        /// </summary>
        [JsonPropertyName("value")]
        public double Value { get; set; }

        /// <summary>
        /// 数据质量（Good/Uncertain/Bad/Unknown）
        /// </summary>
        [JsonPropertyName("quality")]
        public string Quality { get; set; }

        /// <summary>
        /// 时间戳（ISO 8601 格式）
        /// </summary>
        [JsonPropertyName("timestamp")]
        public string Timestamp { get; set; }

        /// <summary>
        /// 通信模式（OPC_DA/OPC_UA/LibPlcTag）
        /// </summary>
        [JsonPropertyName("communicationMode")]
        public string CommunicationMode { get; set; }

        /// <summary>
        /// 设备 ID（可选）
        /// </summary>
        [JsonPropertyName("deviceId")]
        public int? DeviceId { get; set; }

        /// <summary>
        /// 标签 ID（可选）
        /// </summary>
        [JsonPropertyName("tagId")]
        public int? TagId { get; set; }

        /// <summary>
        /// 从 DataCollectedEventArgs 创建 MQTT 数据负载
        /// </summary>
        public static MqttDataPayload FromDataCollectedEvent(DataCollectedEventArgs eventArgs)
        {
            if (eventArgs == null)
                throw new ArgumentNullException(nameof(eventArgs));

            return new MqttDataPayload
            {
                TagName = eventArgs.TagName ?? "Unknown",
                Value = eventArgs.Value,
                Quality = eventArgs.Quality.ToString(),
                Timestamp = eventArgs.Timestamp.ToString("o"), // ISO 8601 格式
                CommunicationMode = eventArgs.CommunicationMode.ToString(),
                TagId = eventArgs.TagId,
                DeviceId = null // 需要从数据库查询或传入
            };
        }

        /// <summary>
        /// 序列化为 JSON 字符串
        /// </summary>
        public string ToJson()
        {
            var options = new JsonSerializerOptions
            {
                WriteIndented = false, // 紧凑格式，节省带宽
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            };

            return JsonSerializer.Serialize(this, options);
        }

        /// <summary>
        /// 从 JSON 字符串反序列化
        /// </summary>
        public static MqttDataPayload FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new ArgumentException("JSON 字符串不能为空", nameof(json));

            return JsonSerializer.Deserialize<MqttDataPayload>(json);
        }
    }

    /// <summary>
    /// MQTT 批量数据上报 JSON 模型
    /// 用于一次性上报多个标签数据
    /// </summary>
    public class MqttBatchDataPayload
    {
        /// <summary>
        /// 批次时间戳（ISO 8601 格式）
        /// </summary>
        [JsonPropertyName("batchTimestamp")]
        public string BatchTimestamp { get; set; }

        /// <summary>
        /// 数据数量
        /// </summary>
        [JsonPropertyName("count")]
        public int Count { get; set; }

        /// <summary>
        /// 数据列表
        /// </summary>
        [JsonPropertyName("data")]
        public MqttDataPayload[] Data { get; set; }

        /// <summary>
        /// 序列化为 JSON 字符串
        /// </summary>
        public string ToJson()
        {
            var options = new JsonSerializerOptions
            {
                WriteIndented = false,
                DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
            };

            return JsonSerializer.Serialize(this, options);
        }

        /// <summary>
        /// 从 JSON 字符串反序列化
        /// </summary>
        public static MqttBatchDataPayload FromJson(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new ArgumentException("JSON 字符串不能为空", nameof(json));

            return JsonSerializer.Deserialize<MqttBatchDataPayload>(json);
        }
    }
}