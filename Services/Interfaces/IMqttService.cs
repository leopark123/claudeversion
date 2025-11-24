using System;
using System.Threading;
using System.Threading.Tasks;

namespace OpcPlcConnector.Services
{
    /// <summary>
    /// MQTT 服务接口
    /// 提供连接、断开、发布等核心功能
    /// </summary>
    public interface IMqttService : IDisposable
    {
        #region 事件

        /// <summary>
        /// 日志消息事件
        /// </summary>
        event EventHandler<string> LogMessage;

        /// <summary>
        /// 连接状态变化事件
        /// </summary>
        event EventHandler<bool> ConnectionStateChanged;

        /// <summary>
        /// 重连尝试事件
        /// </summary>
        event EventHandler<MqttReconnectEventArgs> ReconnectAttempt;

        #endregion

        #region 属性

        /// <summary>
        /// 是否已连接
        /// </summary>
        bool IsConnected { get; }

        /// <summary>
        /// 是否启用自动重连（默认: true）
        /// </summary>
        bool AutoReconnect { get; set; }

        /// <summary>
        /// 重连间隔（毫秒，默认: 5000）
        /// </summary>
        int ReconnectInterval { get; set; }

        /// <summary>
        /// 当前重连尝试次数
        /// </summary>
        int ReconnectAttempts { get; }

        #endregion

        #region 方法

        /// <summary>
        /// 连接到 MQTT Broker
        /// </summary>
        /// <param name="brokerIp">Broker IP 地址</param>
        /// <param name="port">Broker 端口</param>
        /// <param name="clientId">客户端 ID</param>
        /// <param name="username">用户名（可选）</param>
        /// <param name="password">密码（可选）</param>
        /// <param name="cancellationToken">取消令牌</param>
        Task ConnectAsync(
            string brokerIp,
            int port,
            string clientId,
            string username = null,
            string password = null,
            CancellationToken cancellationToken = default);

        /// <summary>
        /// 断开连接
        /// </summary>
        Task DisconnectAsync();

        /// <summary>
        /// 发布消息
        /// </summary>
        /// <param name="topic">主题</param>
        /// <param name="payload">负载（JSON 字符串）</param>
        /// <param name="retain">是否保留消息</param>
        /// <param name="cancellationToken">取消令牌</param>
        Task PublishAsync(
            string topic,
            string payload,
            bool retain = false,
            CancellationToken cancellationToken = default);

        #endregion
    }

    /// <summary>
    /// MQTT 重连事件参数
    /// </summary>
    public class MqttReconnectEventArgs : EventArgs
    {
        /// <summary>
        /// 当前重连尝试次数
        /// </summary>
        public int CurrentAttempt { get; set; }

        /// <summary>
        /// 最大重连次数
        /// </summary>
        public int MaxAttempts { get; set; }

        /// <summary>
        /// 重连进度百分比
        /// </summary>
        public double Progress => (double)CurrentAttempt / MaxAttempts * 100;
    }
}