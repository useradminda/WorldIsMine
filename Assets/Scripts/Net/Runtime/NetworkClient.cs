using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ClientProtocol;
using Google.Protobuf;
using WorldIsMine.Net.Config;
using WorldIsMine.Net.Protocol;
using WorldIsMine.Net.Services;
using WorldIsMine.Net.Transport;

namespace WorldIsMine.Net.Runtime
{
    /// <summary>
    /// 主播连接与绑定启动结果封装，统一承载绑定成功状态及被封禁、踢线或顶号时的中文提示。
    /// </summary>
    public sealed class AnchorSessionStartResult
    {
        /// <summary>使用服务端返回的绑定响应构造会话启动结果。</summary>
        public AnchorSessionStartResult(ClientBindResponse bind)
        {
            Bind = bind;
        }

        public ClientBindResponse Bind { get; }
        public bool Success => Bind?.Accepted == true;
        public string Reason => Bind?.Accepted == false ? Bind.Reason : string.Empty;
        public string TerminationMessage => Reason switch
        {
            "account_banned" => "主播账号已被封禁，请在解封后重新登录。",
            "session_kicked" => "当前连接已被管理员断开，请重新登录。",
            "session_replaced" => "当前连接已被其他登录接管。",
            _ => null
        };
    }

    /// <summary>
    /// 客户端核心网络会话门面，编排双栈传输层（默认 WSS，可热切换 TCP）、消息路由及全部业务服务生命周期。
    /// </summary>
    public sealed class NetworkClient : IDisposable
    {
        private readonly NetworkConfig _config;
        private readonly MessageRouter _router;
        private readonly DualStackTransport _transport;
        private volatile AnchorSessionStartResult _lastStartResult;
        private bool _disposed;

        /// <summary>按给定的网络配置与主线程派发器初始化双栈传输及全部业务模块服务。</summary>
        public NetworkClient(NetworkConfig config, MainThreadDispatcher mainThread)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            MainThread = mainThread ?? throw new ArgumentNullException(nameof(mainThread));
            _config.Validate();

            _router = new MessageRouter();
            _transport = new DualStackTransport(_config.TransportMode);

            Player = new PlayerService(_router, MainThread);
            LiveTest = new LiveTestService(_transport, _router, MainThread);
            Equipment = new EquipmentService(_transport, _router, MainThread);
            Bind = new BindService(_transport, _router, MainThread, _config.RequestTimeout);
            Pk = new PkService(_transport, _router, MainThread);
            Heartbeat = new HeartbeatService(
                _transport,
                _router,
                MainThread,
                _config.HeartbeatInterval);

            Bind.ResponseReceived += OnBindResponse;
            _transport.PacketReceived += OnPacketReceived;
            _transport.PacketSent += OnPacketSent;
            _transport.StateChanged += OnTransportStateChanged;
            _transport.Error += OnTransportError;
        }

        public event Action<TransportState> TransportStateChanged;
        public event Action<BindOptions> BindStarted;
        public event Action<AnchorSessionStartResult> SessionTerminated;
        public event Action<NetPacket> PacketSent;
        public event Action<NetPacket> PacketReceived;
        public event Action<NetPacket> UnhandledPacket;
        public event Action<Exception> Error;

        public MainThreadDispatcher MainThread { get; }
        public PlayerService Player { get; }
        public LiveTestService LiveTest { get; }
        public EquipmentService Equipment { get; }
        public BindService Bind { get; }
        public PkService Pk { get; }
        public HeartbeatService Heartbeat { get; }
        public NetworkTransportMode TransportMode => _config.TransportMode;
        public NetworkTransportMode ActiveTransportMode => _transport.ActiveMode;
        public string CurrentEndpointSummary => _config.GetEndpointSummary();
        public TransportState State => _transport.State;
        public AnchorSessionStartResult LastStartResult => _lastStartResult;

        /// <summary>按当前配置选定的传输模式（WSS 或 TCP）建立到底层主服的网络连接。</summary>
        public Task ConnectAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            _config.Validate();
            if (_config.TransportMode == NetworkTransportMode.WebSocket)
            {
                return _transport.ConnectWebSocketAsync(
                    new Uri(_config.GetEffectiveWebSocketUrl()),
                    _config.ConnectTimeout,
                    cancellationToken);
            }

            return _transport.ConnectTcpAsync(
                _config.Host,
                _config.Port,
                _config.ConnectTimeout,
                cancellationToken);
        }

        /// <summary>在运行期平滑停止当前连接并切换传输模式（WebSocket / Tcp），保留所有上层事件监听。</summary>
        public async Task SwitchTransportModeAsync(NetworkTransportMode mode)
        {
            ThrowIfDisposed();
            await StopAsync().ConfigureAwait(false);
            _config.TransportMode = mode;
            _config.Validate();
            await _transport.ActivateModeAsync(mode).ConfigureAwait(false);
        }

        /// <summary>切换底层传输模式后立即按给定主播身份重新建立连接并完成绑定。</summary>
        public async Task<AnchorSessionStartResult> SwitchTransportAndBindAsync(
            NetworkTransportMode mode,
            BindOptions bind,
            CancellationToken cancellationToken = default)
        {
            await SwitchTransportModeAsync(mode).ConfigureAwait(false);
            return await ConnectAndBindAsync(bind, cancellationToken).ConfigureAwait(false);
        }

        /// <summary>建立底层传输连接并发送主播与直播间绑定请求。</summary>
        public async Task<AnchorSessionStartResult> ConnectAndBindAsync(
            BindOptions bind,
            CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            await ConnectAsync(cancellationToken).ConfigureAwait(false);

            MainThread.Post(() => BindStarted?.Invoke(bind));
            ClientBindResponse bindResponse =
                await Bind.BindAsync(bind, cancellationToken).ConfigureAwait(false);
            return _lastStartResult ?? new AnchorSessionStartResult(bindResponse);
        }

        /// <summary>处理绑定响应：成功时启动心跳并设置 PK 身份，收到踢线/封禁/顶号时终止连接并通知主线程。</summary>
        private void OnBindResponse(ClientBindResponse response)
        {
            var result = new AnchorSessionStartResult(response);
            if (response.Accepted)
            {
                Pk.SetIdentity(response.AnchorId, response.RoomId);
                Heartbeat.Start(response.AnchorId, response.RoomId);
                _lastStartResult = result;
            }
            else if (result.TerminationMessage != null)
            {
                _lastStartResult = result;
                Heartbeat.Stop();
                Pk.Reset();
                _transport.DisconnectAfterPacket();
                MainThread.Post(() =>
                {
                    if (ReferenceEquals(result, _lastStartResult))
                        SessionTerminated?.Invoke(result);
                });
            }
            else if (_lastStartResult?.Success != true)
            {
                _lastStartResult = result;
            }
        }

        /// <summary>停止周期心跳并平滑关闭当前活动的底层传输连接。</summary>
        public async Task StopAsync()
        {
            Heartbeat.Stop();
            await _transport.StopAsync().ConfigureAwait(false);
        }

        /// <summary>在主线程广播收包日志并交由协议路由器分发给对应业务服务。</summary>
        private void OnPacketReceived(NetPacket packet)
        {
            MainThread.Post(() => PacketReceived?.Invoke(packet));

            try
            {
                if (!_router.Dispatch(packet))
                    MainThread.Post(() => UnhandledPacket?.Invoke(packet));
            }
            catch (InvalidProtocolBufferException ex)
            {
                MainThread.Post(() => Error?.Invoke(ex));
            }
            catch (Exception ex)
            {
                MainThread.Post(() => Error?.Invoke(ex));
            }
        }

        /// <summary>将发包通知投递至 Unity 主线程。</summary>
        private void OnPacketSent(NetPacket packet)
        {
            MainThread.Post(() => PacketSent?.Invoke(packet));
        }

        /// <summary>响应底层传输连接状态变化，在断连时清理挂起的绑定请求、PK 会话缓存与心跳任务。</summary>
        private void OnTransportStateChanged(TransportState state)
        {
            if (state == TransportState.Connecting)
                _lastStartResult = null;

            if (state == TransportState.Disconnected)
            {
                var exception = new IOException("Network connection was closed.");
                Bind.FailPending(exception);
                Pk.Reset();
                Heartbeat.Stop();
            }

            MainThread.Post(() => TransportStateChanged?.Invoke(state));
        }

        /// <summary>将底层传输异常投递至 Unity 主线程。</summary>
        private void OnTransportError(Exception exception)
        {
            MainThread.Post(() => Error?.Invoke(exception));
        }

        /// <summary>检查当前客户端实例是否已被销毁。</summary>
        private void ThrowIfDisposed()
        {
            if (_disposed)
                throw new ObjectDisposedException(nameof(NetworkClient));
        }

        /// <summary>释放心跳与底层双栈传输实例。</summary>
        public void Dispose()
        {
            if (_disposed)
                return;

            Heartbeat.Dispose();
            _transport.Dispose();
            _disposed = true;
        }
    }
}
