using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ClientProtocol;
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
            "auth_ticket_revoked" => "本场凭据已失效，请从直播伴侣重新启动游戏。",
            "auth_identity_mismatch" => "直播间或主播身份不一致，请从直播伴侣重新启动游戏。",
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
        private readonly object _stopGate = new object();
        private Task _stopping = Task.CompletedTask;
        private volatile AnchorSessionStartResult _lastStartResult;
        private ClientBindResponse _roundOwner;
        private volatile AnchorSessionStartResult _configuredSession;
        private volatile AnchorSessionStartResult _loadedSession;
        private volatile GameConfigService _configuring;
        private volatile S2CGameConfigPush _gameConfig;
        private bool _disposed;

        /// <summary>按给定的网络配置与主线程派发器初始化双栈传输及全部业务模块服务。</summary>
        public NetworkClient(NetworkConfig config, MainThreadDispatcher mainThread)
        {
            _config = config ?? throw new ArgumentNullException(nameof(config));
            MainThread = mainThread ?? throw new ArgumentNullException(nameof(mainThread));
            _config.Validate();

            _router = new MessageRouter();
            _router.Register(RequestCode.S2CGameConfig, ActionCode.None,
                S2CGameConfigPush.Parser, OnGameConfig);
            _transport = new DualStackTransport(_config.TransportMode);

            Player = new PlayerService(_router, MainThread);
            LiveTest = new LiveTestService(_transport, _router, MainThread);
            Equipment = new EquipmentService(_transport, _router, MainThread);
            Bind = new BindService(_transport, _router, MainThread, _config.RequestTimeout);
            Pk = new PkService(_transport, _router, MainThread, Player.LocalRounds);
            Heartbeat = new HeartbeatService(
                _transport,
                _router,
                MainThread,
                _config.HeartbeatInterval,
                _config.RequestTimeout,
                Player.LocalRounds);
            Heartbeat.ConnectionFailed += token => { _ = StopAsync(token); };
            Heartbeat.Error += ex => Error?.Invoke(ex);

            Bind.ResponseReceived += OnBindResponse;
            _transport.PacketReceived += OnPacketReceived;
            _transport.PacketSent += OnPacketSent;
            _transport.StateChanged += OnTransportStateChanged;
            _transport.Error += OnTransportError;
        }

        public event Action<TransportState> TransportStateChanged;
        public event Action<BindOptions> BindStarted;
        public event Action<AnchorSessionStartResult> SessionTerminated;
        /// <summary>配置校验成功后，仅向主线程通知已生效版本。</summary>
        public event Action<string> GameConfigLoaded;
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
        /// <summary>上次通过校验的整份配置副本。旧快照不会使新连接自动就绪。</summary>
        public S2CGameConfigPush CurrentGameConfig => _gameConfig?.Clone();
        /// <summary>业务层只接收单条规则的副本，避免对每件礼物复制整个配置。</summary>
        internal GameGiftConfig FindGift(int id)
        {
            var config = _gameConfig;
            if (config != null)
                foreach (var gift in config.Gifts)
                    if (gift.Id == id) return gift.Clone();
            return null;
        }
        public bool IsGameConfigReady
        {
            get
            {
                AnchorSessionStartResult session = _configuredSession;
                return session != null && ReferenceEquals(session, _lastStartResult) &&
                    State == TransportState.Connected;
            }
        }

        /// <summary>按当前配置选定的传输模式（WSS 或 TCP）建立到底层主服的网络连接。</summary>
        public async Task ConnectAsync(CancellationToken cancellationToken = default)
        {
            ThrowIfDisposed();
            _config.Validate();
            Task stopping;
            lock (_stopGate)
                stopping = _stopping;
            await stopping.ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (_config.TransportMode == NetworkTransportMode.WebSocket)
            {
                await _transport.ConnectWebSocketAsync(
                    new Uri(_config.GetEffectiveWebSocketUrl()),
                    _config.ConnectTimeout,
                    cancellationToken).ConfigureAwait(false);
                return;
            }

            await _transport.ConnectTcpAsync(
                _config.Host,
                _config.Port,
                _config.ConnectTimeout,
                cancellationToken).ConfigureAwait(false);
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
            try
            {
                return await BindConnectedAsync(bind, cancellationToken).ConfigureAwait(false);
            }
            catch
            {
                // 绑定超时后必须关闭旧连接，防止迟到的回包被下一次绑定误用。
                await StopAsync().ConfigureAwait(false);
                throw;
            }
        }

        /// <summary>在当前连接发起绑定。接收线程在处理下一个包之前完成身份切换。</summary>
        private async Task<AnchorSessionStartResult> BindConnectedAsync(
            BindOptions bind, CancellationToken cancellationToken)
        {
            if (BindStarted != null)
            {
                // 日志和监控订阅方只需要业务身份，票据不进入主线程事件队列。
                var identity = new BindOptions
                {
                    AnchorId = bind.AnchorId, AnchorName = bind.AnchorName,
                    RoomId = bind.RoomId, Platform = bind.Platform
                };
                MainThread.Post(() => BindStarted?.Invoke(identity));
            }
            ClientBindResponse bindResponse =
                await Bind.BindAsync(bind, cancellationToken).ConfigureAwait(false);
            return _lastStartResult ?? new AnchorSessionStartResult(bindResponse);
        }

        /// <summary>正式启动和续登都先绑定，再等待该连接新推送的全量配置，不阻塞后续 PK 快照。</summary>
        public async Task<AnchorSessionStartResult> ConnectAndConfigureAsync(
            BindOptions bind, CancellationToken cancellationToken = default)
        {
            if (bind == null)
                throw new ArgumentNullException(nameof(bind));
            bind.Validate();
            await ConnectAsync(cancellationToken).ConfigureAwait(false);
            var attempt = new GameConfigService(bind);
            _configuring = attempt;
            try
            {
                AnchorSessionStartResult result = await BindConnectedAsync(bind, cancellationToken)
                    .ConfigureAwait(false);
                if (!result.Success)
                {
                    await StopAsync().ConfigureAwait(false);
                    return result;
                }

                await attempt.WaitAsync(_config.RequestTimeout, cancellationToken).ConfigureAwait(false);
                cancellationToken.ThrowIfCancellationRequested();
                if (!ReferenceEquals(_configuredSession, result) || !IsGameConfigReady)
                    throw new IOException("配置到达前连接已失效。");
                return result;
            }
            catch
            {
                await StopAsync().ConfigureAwait(false);
                AnchorSessionStartResult last = _lastStartResult;
                if (last?.TerminationMessage != null)
                    return last;
                throw;
            }
            finally
            {
                _configuring = null;
            }
        }

        /// <summary>配置到达即可接收业务，正式直播还要等本连接的查局许可。许可包不能替换配置。</summary>
        private void OnGameConfig(S2CGameConfigPush push, NetPacket packet)
        {
            AnchorSessionStartResult session = _lastStartResult;
            if (session?.Success != true)
                throw new InvalidDataException("收到未绑定连接的游戏配置。");
            if (ReferenceEquals(_configuredSession, session))
                return;
            if (push.LiveReadyOnly)
            {
                if (!session.Bind.WaitForLiveReady || !ReferenceEquals(_loadedSession, session) ||
                    push.Version.Length != 0 || push.Gifts.Count + push.Equipments.Count + push.Buffs.Count +
                    push.FlyObjects.Count + push.Skills.Count + push.Soldiers.Count != 0)
                    throw new InvalidDataException("开推许可早于本次完整配置或包含其他数据。");
            }
            else
            {
                if (ReferenceEquals(_loadedSession, session)) return;
                GameConfigValidator.Validate(push, session.Bind.Platform);
                _gameConfig = push;
                _configuring?.Flush(Dispatch);
                _loadedSession = session;
                if (session.Bind.WaitForLiveReady) return;
            }
            string version = _gameConfig.Version;
            _configuredSession = session;
            if (session.Bind.WaitForLiveReady) Heartbeat.EnableLocalRounds();
            _configuring?.Complete();
            MainThread.Post(() =>
            {
                if (ReferenceEquals(_configuredSession, session))
                    GameConfigLoaded?.Invoke(version);
            });
        }

        /// <summary>处理绑定响应：成功时启动心跳并设置 PK 身份，收到踢线/封禁/顶号时终止连接并通知主线程。</summary>
        private void OnBindResponse(ClientBindResponse response)
        {
            var result = new AnchorSessionStartResult(response);
            if (response.Accepted)
            {
                GameConfigService waiting = _configuring;
                if (waiting != null && !waiting.Matches(response))
                {
                    var error = new InvalidDataException("绑定身份与本次登录不一致。");
                    Bind.FailPending(error);
                    waiting.Fail(error);
                    _transport.DisconnectAfterPacket();
                    return;
                }
                if (_roundOwner != null && (_roundOwner.AnchorId != response.AnchorId ||
                    _roundOwner.RoomId != response.RoomId || _roundOwner.Platform != response.Platform))
                    Player.LocalRounds.Reset();
                _roundOwner = response;
                Pk.SetIdentity(response.AnchorId, response.RoomId);
                Heartbeat.Start(response.AnchorId, response.RoomId);
                _lastStartResult = result;
            }
            else if (result.TerminationMessage != null)
            {
                _lastStartResult = result;
                _configuredSession = null;
                _loadedSession = null;
                _configuring?.Fail(new IOException("主播会话已被终止。"));
                Heartbeat.Stop();
                Player.LocalRounds.Reset();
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
        public Task StopAsync() => StopAsync(CancellationToken.None);

        /// <summary>心跳失败与主动停机共用一个关闭任务，已取消的旧心跳无权关闭重连后的新连接。</summary>
        private Task StopAsync(CancellationToken heartbeat)
        {
            lock (_stopGate)
            {
                if (heartbeat.IsCancellationRequested || !_stopping.IsCompleted)
                    return _stopping;
                Heartbeat.Stop();
                _stopping = _transport.StopAsync();
                return _stopping;
            }
        }

        /// <summary>在主线程广播收包日志并交由协议路由器分发给对应业务服务。</summary>
        private void OnPacketReceived(NetPacket packet)
        {
            if (PacketReceived != null)
                MainThread.Post(() => PacketReceived?.Invoke(packet));

            GameConfigService waiting = _configuring;
            try
            {
                if (waiting != null && _loadedSession == null &&
                    packet.RequestCode != RequestCode.Bind && packet.RequestCode != RequestCode.Beat &&
                    packet.RequestCode != RequestCode.S2CGameConfig)
                {
                    if (!waiting.TryDefer(packet))
                    {
                        // 暂时拥塞时换票重连，配置格式或内容错误仍须拒绝启动。
                        var error = new IOException("首份配置到达前收到过多业务数据。");
                        waiting.Fail(error);
                        Bind.FailPending(error);
                        _transport.DisconnectAfterPacket();
                    }
                    return;
                }
                Dispatch(packet);
            }
            catch (Exception ex)
            {
                if (waiting != null && !IsGameConfigReady)
                {
                    var failure = ex as InvalidDataException ??
                        new InvalidDataException("登录或配置包解析失败。", ex);
                    waiting.Fail(failure);
                    Bind.FailPending(failure);
                    _transport.DisconnectAfterPacket();
                }
                MainThread.Post(() => Error?.Invoke(ex));
            }
        }

        /// <summary>在同一个接收线程按顺序解析帧，包括配置前已到达的少量业务消息。</summary>
        private void Dispatch(NetPacket packet)
        {
            if (!_router.Dispatch(packet))
                MainThread.Post(() => UnhandledPacket?.Invoke(packet));
        }

        /// <summary>将发包通知投递至 Unity 主线程。</summary>
        private void OnPacketSent(NetPacket packet)
        {
            if (PacketSent == null)
                return;
            if (packet.RequestCode == RequestCode.Bind)
                packet = new NetPacket(packet.RequestCode, packet.ActionCode, packet.MessageId, Array.Empty<byte>());
            MainThread.Post(() => PacketSent?.Invoke(packet));
        }

        /// <summary>响应底层传输连接状态变化，在断连时清理挂起的绑定请求、PK 会话缓存与心跳任务。</summary>
        private void OnTransportStateChanged(TransportState state)
        {
            if (state == TransportState.Connecting)
                _lastStartResult = null;

            if (state == TransportState.Disconnected || state == TransportState.Stopped)
            {
                var exception = new IOException("Network connection was closed.");
                _configuredSession = null;
                _loadedSession = null;
                _configuring?.Fail(exception);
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

            StopAsync().GetAwaiter().GetResult();
            Heartbeat.Dispose();
            _transport.Dispose();
            _disposed = true;
        }
    }
}
