using System;
using System.Threading;
using System.Threading.Tasks;
using WorldIsMine.Net.Config;
using WorldIsMine.Net.Protocol;

namespace WorldIsMine.Net.Transport
{
    /// <summary>
    /// 支持运行期动态切换 WebSocket (ws/wss) 与原生 TCP 的双栈传输代理。
    /// 用于保持上层业务服务事件订阅长期不变，同时允许在游戏联调面板或重连流程中无缝切换底层传输通道。
    /// </summary>
    public sealed class DualStackTransport : ITransport
    {
        private readonly WebSocketTransport _webSocketTransport = new WebSocketTransport();
        private readonly TcpTransport _tcpTransport = new TcpTransport();
        private readonly object _switchLock = new object();

        private ITransport _active;
        private NetworkTransportMode _activeMode;
        private bool _disposed;

        public event Action<TransportState> StateChanged;
        public event Action<NetPacket> PacketSent;
        public event Action<NetPacket> PacketReceived;
        public event Action<Exception> Error;

        /// <summary>初始化双栈传输代理并设置初始传输模式。</summary>
        public DualStackTransport(NetworkTransportMode initialMode = NetworkTransportMode.WebSocket)
        {
            _activeMode = initialMode;
            _active = initialMode == NetworkTransportMode.WebSocket
                ? (ITransport)_webSocketTransport
                : _tcpTransport;

            WireEvents(_webSocketTransport);
            WireEvents(_tcpTransport);
        }

        /// <summary>获取当前激活的底层传输模式。</summary>
        public NetworkTransportMode ActiveMode
        {
            get
            {
                lock (_switchLock)
                    return _activeMode;
            }
        }

        /// <summary>获取当前激活传输通道的连接状态。</summary>
        public TransportState State
        {
            get
            {
                lock (_switchLock)
                    return _active.State;
            }
        }

        /// <summary>切换至 WebSocket 通道并建立连接；若此前处于 TCP 连接状态则先平滑关闭旧通道。</summary>
        public async Task ConnectWebSocketAsync(
            Uri uri,
            TimeSpan timeout,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            await ActivateModeAsync(NetworkTransportMode.WebSocket).ConfigureAwait(false);
            await _webSocketTransport.ConnectAsync(uri, timeout, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>切换至原生 TCP 通道并建立连接；若此前处于 WebSocket 连接状态则先平滑关闭旧通道。</summary>
        public async Task ConnectTcpAsync(
            string host,
            int port,
            TimeSpan timeout,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            await ActivateModeAsync(NetworkTransportMode.Tcp).ConfigureAwait(false);
            await _tcpTransport.ConnectAsync(host, port, timeout, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>通过当前激活的底层传输通道串行发送二进制协议帧。</summary>
        public Task<long> SendAsync(
            RequestCode requestCode,
            ActionCode actionCode,
            byte[] body,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ITransport current;
            lock (_switchLock)
                current = _active;
            return current.SendAsync(requestCode, actionCode, body, cancellationToken);
        }

        /// <summary>在收包回调中通知当前激活通道在消费完本帧后断开。</summary>
        public void DisconnectAfterPacket()
        {
            ITransport current;
            lock (_switchLock)
                current = _active;
            current.DisconnectAfterPacket();
        }

        /// <summary>平滑停止当前激活的底层传输连接。</summary>
        public Task StopAsync()
        {
            ITransport current;
            lock (_switchLock)
                current = _active;
            return current.StopAsync();
        }

        /// <summary>停用旧传输通道并将指定模式切换为当前激活通道。</summary>
        public async Task ActivateModeAsync(NetworkTransportMode targetMode)
        {
            ThrowIfDisposed();
            ITransport previous = null;
            lock (_switchLock)
            {
                if (_activeMode != targetMode)
                {
                    previous = _active;
                }
            }

            if (previous != null)
                await previous.StopAsync().ConfigureAwait(false);

            lock (_switchLock)
            {
                _activeMode = targetMode;
                _active = targetMode == NetworkTransportMode.WebSocket
                    ? (ITransport)_webSocketTransport
                    : _tcpTransport;
            }
        }

        /// <summary>为单个底层传输实例绑定事件转发，仅转发当前激活通道的事件以避免切换时残留信号干扰。</summary>
        private void WireEvents(ITransport source)
        {
            source.StateChanged += state =>
            {
                if (IsActiveSource(source))
                    StateChanged?.Invoke(state);
            };
            source.PacketSent += packet =>
            {
                if (IsActiveSource(source))
                    PacketSent?.Invoke(packet);
            };
            source.PacketReceived += packet =>
            {
                if (IsActiveSource(source))
                    PacketReceived?.Invoke(packet);
            };
            source.Error += ex =>
            {
                if (IsActiveSource(source))
                    Error?.Invoke(ex);
            };
        }

        /// <summary>判断事件来源是否为当前处于激活态的传输实例。</summary>
        private bool IsActiveSource(ITransport candidate)
        {
            lock (_switchLock)
                return ReferenceEquals(_active, candidate);
        }

        /// <summary>检查当前双栈传输代理是否已被销毁。</summary>
        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(DualStackTransport));
        }

        /// <summary>释放双栈传输层持有的 WebSocket 与 TCP 资源。</summary>
        public void Dispose()
        {
            if (_disposed)
                return;

            _webSocketTransport.Dispose();
            _tcpTransport.Dispose();
            _disposed = true;
        }
    }
}
