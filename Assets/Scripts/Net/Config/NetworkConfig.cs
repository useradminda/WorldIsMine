using System;

namespace WorldIsMine.Net.Config
{
    /// <summary>
    /// 客户端连接主服所使用的底层传输模式，默认采用公网 WebSocket (WSS) 模式，并保留原生 TCP 可随时切换。
    /// </summary>
    public enum NetworkTransportMode
    {
        WebSocket = 0,
        Tcp = 1
    }

    /// <summary>
    /// 客户端网络连接配置，默认启用公网 WSS 长连接，支持在 Inspector 或运行期动态切换 WSS 与原生 TCP。
    /// </summary>
    [Serializable]
    public sealed class NetworkConfig
    {
        public const string DefaultWebSocketUrl = "wss://skbz.cgtrow.cn/ws";
        public const string DefaultTcpHost = "127.0.0.1";
        public const int DefaultTcpPort = 30017;

        public NetworkTransportMode TransportMode = NetworkTransportMode.WebSocket;
        public string WebSocketUrl = DefaultWebSocketUrl;
        public string Host = DefaultTcpHost;
        public int Port = DefaultTcpPort;
        public float ConnectTimeoutSeconds = 10f;
        public float RequestTimeoutSeconds = 10f;
        public float HeartbeatIntervalSeconds = 20f;

        public TimeSpan ConnectTimeout => TimeSpan.FromSeconds(Math.Max(1f, ConnectTimeoutSeconds));
        public TimeSpan RequestTimeout => TimeSpan.FromSeconds(Math.Max(1f, RequestTimeoutSeconds));
        public TimeSpan HeartbeatInterval => TimeSpan.FromSeconds(Math.Max(1f, HeartbeatIntervalSeconds));

        /// <summary>获取实际生效的 WebSocket 地址；当旧场景反序列化为空字符串时自动回退至默认公网 WSS 地址。</summary>
        public string GetEffectiveWebSocketUrl()
        {
            return string.IsNullOrWhiteSpace(WebSocketUrl)
                ? DefaultWebSocketUrl
                : WebSocketUrl.Trim();
        }

        /// <summary>获取当前选定传输模式的可读连接端点摘要，用于运行日志与测试面板展示。</summary>
        public string GetEndpointSummary()
        {
            return TransportMode == NetworkTransportMode.WebSocket
                ? GetEffectiveWebSocketUrl()
                : $"tcp://{Host}:{Port}";
        }

        /// <summary>校验当前选定传输模式对应的 WebSocket URL 或 TCP 主机端口配置是否合法。</summary>
        public void Validate()
        {
            if (TransportMode == NetworkTransportMode.WebSocket)
            {
                string effectiveUrl = GetEffectiveWebSocketUrl();
                if (!Uri.TryCreate(effectiveUrl, UriKind.Absolute, out Uri uri) ||
                    (!string.Equals(uri.Scheme, "ws", StringComparison.OrdinalIgnoreCase) &&
                     !string.Equals(uri.Scheme, "wss", StringComparison.OrdinalIgnoreCase)))
                {
                    throw new InvalidOperationException($"WebSocketUrl must be an absolute ws:// or wss:// URI: {effectiveUrl}");
                }

                return;
            }

            if (string.IsNullOrWhiteSpace(Host))
                throw new InvalidOperationException("Network host is required.");

            if (Port <= 0 || Port > 65535)
                throw new InvalidOperationException($"Network port is invalid: {Port}.");
        }
    }
}
