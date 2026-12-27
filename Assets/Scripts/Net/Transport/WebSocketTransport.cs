using System;
using System.IO;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;
using WorldIsMine.Net.Protocol;

namespace WorldIsMine.Net.Transport
{
    /// <summary>
    /// 基于标准 WebSocket (ws:// 或 wss://) 的二进制帧传输实现。
    /// 用于公网 HTTPS/443 反向代理网关接入场景，收发与 TcpTransport 完全一致的 20 字节小端头 + Protobuf 消息帧。
    /// </summary>
    public sealed class WebSocketTransport : ITransport
    {
        private readonly PacketReader _reader = new PacketReader();
        private readonly SemaphoreSlim _sendLock = new SemaphoreSlim(1, 1);
        private readonly object _stateLock = new object();

        private ClientWebSocket _webSocket;
        private CancellationTokenSource _lifetime;
        private Task _readTask;
        private long _nextMessageId;
        private TransportState _state = TransportState.Disconnected;
        private bool _disposed;

        public event Action<TransportState> StateChanged;
        public event Action<NetPacket> PacketSent;
        public event Action<NetPacket> PacketReceived;
        public event Action<Exception> Error;

        /// <summary>获取当前 WebSocket 传输连接状态。</summary>
        public TransportState State
        {
            get
            {
                lock (_stateLock)
                    return _state;
            }
        }

        /// <summary>建立到指定 ws:// 或 wss:// 地址的 WebSocket 连接并启动后台收包循环。</summary>
        public async Task ConnectAsync(
            Uri uri,
            TimeSpan timeout,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            if (uri == null)
                throw new ArgumentNullException(nameof(uri));
            if (State == TransportState.Connected || State == TransportState.Connecting)
                throw new InvalidOperationException($"Transport is already {State}.");

            await StopAsync().ConfigureAwait(false);
            SetState(TransportState.Connecting);

            _reader.Reset();
            Interlocked.Exchange(ref _nextMessageId, 0);
            _lifetime = new CancellationTokenSource();
            _webSocket = new ClientWebSocket();
            _webSocket.Options.KeepAliveInterval = TimeSpan.FromSeconds(20);

            try
            {
                using var connectCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                connectCts.CancelAfter(timeout);
                try
                {
                    await _webSocket.ConnectAsync(uri, connectCts.Token).ConfigureAwait(false);
                }
                catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
                {
                    throw new TimeoutException($"Connect to {uri} timed out after {timeout}.");
                }

                SetState(TransportState.Connected);
                CancellationToken token = _lifetime.Token;
                _readTask = Task.Run(() => ReadLoopAsync(token));
            }
            catch
            {
                CloseCore();
                SetState(TransportState.Disconnected);
                throw;
            }
        }

        /// <summary>将消息编码为标准二进制帧并通过单写锁串行发送至服务端。</summary>
        public async Task<long> SendAsync(
            RequestCode requestCode,
            ActionCode actionCode,
            byte[] body,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            ClientWebSocket ws = _webSocket;
            if (State != TransportState.Connected || ws == null || ws.State != WebSocketState.Open)
                throw new InvalidOperationException("Transport is not connected.");

            PacketCodec.ValidateClientRequest(body);
            await _sendLock.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                long messageId = Interlocked.Increment(ref _nextMessageId);
                byte[] frame = PacketCodec.Encode(requestCode, actionCode, messageId, body);
                await ws.SendAsync(
                        new ArraySegment<byte>(frame),
                        WebSocketMessageType.Binary,
                        endOfMessage: true,
                        cancellationToken)
                    .ConfigureAwait(false);
                PacketSent?.Invoke(new NetPacket(requestCode, actionCode, messageId, body));
                return messageId;
            }
            finally
            {
                _sendLock.Release();
            }
        }

        /// <summary>在接收回调中标记当前包消费结束后退出读取循环。</summary>
        public void DisconnectAfterPacket()
        {
            SetState(TransportState.Stopping);
        }

        /// <summary>平滑关闭 WebSocket 会话并等待后台读取任务结束。</summary>
        public async Task StopAsync()
        {
            Task readTask = _readTask;
            ClientWebSocket ws = _webSocket;
            if (ws == null && readTask == null)
            {
                if (State != TransportState.Stopped)
                    SetState(TransportState.Stopped);
                return;
            }

            SetState(TransportState.Stopping);
            if (ws != null && (ws.State == WebSocketState.Open || ws.State == WebSocketState.CloseReceived))
            {
                try
                {
                    using var closeCts = new CancellationTokenSource(TimeSpan.FromSeconds(1));
                    await ws.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "client_stop", closeCts.Token)
                        .ConfigureAwait(false);
                }
                catch
                {
                }
            }

            CloseCore();
            if (readTask != null)
            {
                try
                {
                    await readTask.ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                }
                catch (Exception ex)
                {
                    Error?.Invoke(ex);
                }
            }

            _readTask = null;
            SetState(TransportState.Stopped);
        }

        /// <summary>持续接收服务端二进制 WebSocket 帧并按统一帧协议拆包分发。</summary>
        private async Task ReadLoopAsync(CancellationToken cancellationToken)
        {
            var chunk = new byte[8192];
            try
            {
                while (!cancellationToken.IsCancellationRequested)
                {
                    ClientWebSocket ws = _webSocket;
                    if (ws == null)
                        return;

                    WebSocketReceiveResult result = await ws.ReceiveAsync(
                            new ArraySegment<byte>(chunk, 0, Math.Min(chunk.Length, _reader.RemainingCapacity)),
                            cancellationToken)
                        .ConfigureAwait(false);
                    if (result.MessageType == WebSocketMessageType.Close)
                        throw new EndOfStreamException("Server closed the WebSocket connection.");
                    if (result.MessageType != WebSocketMessageType.Binary)
                        throw new InvalidDataException("Server sent a non-binary WebSocket frame.");

                    if (result.Count > 0)
                    {
                        _reader.Append(chunk, 0, result.Count);
                        while (true)
                        {
                            PacketReadStatus status = _reader.TryRead(out NetPacket packet);
                            if (status == PacketReadStatus.NeedMoreData)
                                break;
                            if (status == PacketReadStatus.InvalidPacket)
                                throw new InvalidDataException("Server sent an invalid packet length.");

                            PacketReceived?.Invoke(packet);
                            if (State != TransportState.Connected)
                                return;
                        }
                    }
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (ObjectDisposedException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (WebSocketException) when (cancellationToken.IsCancellationRequested)
            {
            }
            catch (Exception ex)
            {
                Error?.Invoke(ex);
            }
            finally
            {
                CloseCore();
                SetState(TransportState.Disconnected);
            }
        }

        /// <summary>取消生命周期令牌并清理底层 ClientWebSocket 实例与拆包缓冲。</summary>
        private void CloseCore()
        {
            try
            {
                _lifetime?.Cancel();
            }
            catch (ObjectDisposedException)
            {
            }

            try
            {
                _webSocket?.Abort();
            }
            catch
            {
            }

            try
            {
                _webSocket?.Dispose();
            }
            catch
            {
            }

            _webSocket = null;
            _lifetime?.Dispose();
            _lifetime = null;
            _reader.Reset();
        }

        /// <summary>线程安全地更新状态并在状态变更时派发事件。</summary>
        private void SetState(TransportState state)
        {
            bool changed;
            lock (_stateLock)
            {
                changed = _state != state;
                _state = state;
            }

            if (changed)
                StateChanged?.Invoke(state);
        }

        /// <summary>检查当前实例是否已被释放。</summary>
        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(WebSocketTransport));
        }

        /// <summary>释放传输层占用的连接与同步锁资源。</summary>
        public void Dispose()
        {
            if (_disposed)
                return;

            StopAsync().GetAwaiter().GetResult();
            _sendLock.Dispose();
            _disposed = true;
        }
    }
}
