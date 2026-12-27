using System;
using System.Threading;
using System.Threading.Tasks;
using ClientProtocol;
using Google.Protobuf;
using WorldIsMine.Net.Protocol;
using WorldIsMine.Net.Runtime;
using WorldIsMine.Net.Transport;

namespace WorldIsMine.Net.Services
{
    /// <summary>绑定后周期探测主服，检测无读写异常但不再回包的半开连接。</summary>
    public sealed class HeartbeatService : IDisposable
    {
        /// <summary>每次绑定独立持有探测状态。旧循环结束时不能清理新连接正在等待的回包。</summary>
        private sealed class Session
        {
            public readonly string ClientId;
            public readonly string RoomId;
            public readonly CancellationTokenSource Lifetime = new CancellationTokenSource();
            public volatile TaskCompletionSource<ClientHeartbeat> Pending;
            public long SentAt;
            public readonly CancellationToken Token;
            public readonly SemaphoreSlim RoundGate = new SemaphoreSlim(1, 1);
            public volatile bool RoundsReady;
            public volatile TaskCompletionSource<ClientHeartbeat> RoundReply;
            public long RoundSentAt;
            public string ExpectedRound;

            /// <summary>冻结本连接的主服身份。</summary>
            public Session(string clientId, string roomId)
            {
                Token = Lifetime.Token;
                ClientId = clientId ?? string.Empty;
                RoomId = roomId ?? string.Empty;
            }
        }

        private readonly ITransport _transport;
        private readonly TimeSpan _interval;
        private readonly TimeSpan _timeout;
        private readonly MainThreadDispatcher _mainThread;
        private Session _session;
        private readonly LocalGiftRounds _rounds;
        private const string RoundTag = "local_round";

        public event Action<ClientHeartbeat> HeartbeatReceived;
        public event Action<Exception> Error;
        internal event Action<CancellationToken> ConnectionFailed;

        /// <summary>接收线程直接完成回包匹配，心跳判定不依赖 Unity 帧率。</summary>
        public HeartbeatService(
            ITransport transport,
            MessageRouter router,
            MainThreadDispatcher mainThread,
            TimeSpan interval,
            TimeSpan? timeout = null,
            LocalGiftRounds rounds = null)
        {
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _mainThread = mainThread ?? throw new ArgumentNullException(nameof(mainThread));
            _interval = interval;
            _timeout = timeout ?? TimeSpan.FromSeconds(10);
            _rounds = rounds;
            if (_rounds != null) _rounds.Changed += ReportLocalRound;

            router.Register(
                RequestCode.Beat,
                ActionCode.None,
                ClientHeartbeat.Parser,
                OnResponse);
        }

        /// <summary>为新绑定启动独立心跳循环。</summary>
        public void Start(string clientId, string roomId)
        {
            Stop();
            var session = new Session(clientId, roomId);
            CancellationToken token = session.Lifetime.Token;
            Volatile.Write(ref _session, session);
            _ = Task.Run(() => RunAsync(session, token));
        }

        /// <summary>正常断开、撤权或顶号时取消本次等待，不上报超时。</summary>
        public void Stop()
        {
            Session session = Interlocked.Exchange(ref _session, null);
            if (session == null)
                return;
            lock (session) _rounds?.Disconnected();
            session.Lifetime.Cancel();
            session.Lifetime.Dispose();
        }

        /// <summary>正式重绑先等查局许可，再同步仍在进行的普通局。PK 期间不发送普通局信号。</summary>
        internal void EnableLocalRounds()
        {
            Session session = Volatile.Read(ref _session);
            if (session == null || _rounds == null) return;
            session.RoundsReady = true;
            ReportLocalRound();
        }

        private void ReportLocalRound()
        {
            Session session = Volatile.Read(ref _session);
            if (session?.RoundsReady != true) return;
            // 许可和普通场切换分属收包线程与主线程，读取局号和排入发送队列必须同序。
            lock (session)
            {
                string round = _rounds.CurrentId;
                if (round != null) _ = ReportLocalRoundAsync(session, round);
            }
        }

        /// <summary>仅在开局、结束和重绑时同步。按当前连接串行写并核对回包，周期心跳不带局号。</summary>
        private async Task ReportLocalRoundAsync(Session session, string round)
        {
            CancellationToken token = session.Token;
            try
            {
                await session.RoundGate.WaitAsync(token).ConfigureAwait(false);
                try
                {
                    token.ThrowIfCancellationRequested();
                    if (_rounds.CurrentId == null) return;
                    var request = CreateHeartbeat(session);
                    request.Tag = RoundTag;
                    request.LocalRoundId = session.ExpectedRound = round;
                    request.ClientTimeMs = Math.Max(request.ClientTimeMs, session.RoundSentAt + 1);
                    Interlocked.Exchange(ref session.RoundSentAt, request.ClientTimeMs);
                    session.RoundReply = new TaskCompletionSource<ClientHeartbeat>(
                        TaskCreationOptions.RunContinuationsAsynchronously);
                    await RequestAwaiter<ClientHeartbeat>.WaitAsync(session.RoundReply.Task, _timeout, token,
                        ct => SendAsync(request, ct)).ConfigureAwait(false);
                }
                finally
                {
                    session.RoundReply = null;
                    session.RoundGate.Release();
                }
            }
            catch (Exception ex)
            {
                // PK 接管或下一局已替换该信号，迟到的失败无权断开健康连接。
                if (token.IsCancellationRequested || _rounds.CurrentId != round) return;
                ConnectionFailed?.Invoke(token);
                _mainThread.Post(() => Error?.Invoke(ex));
            }
        }

        /// <summary>手动发包供联调使用，不代替周期探测。</summary>
        public Task SendOnceAsync(CancellationToken cancellationToken = default)
        {
            return SendAsync(CreateHeartbeat(Volatile.Read(ref _session)), cancellationToken);
        }

        /// <summary>构建带毫秒时间戳的心跳，主服会原样回传客户端字段。</summary>
        private static ClientHeartbeat CreateHeartbeat(Session session) => new ClientHeartbeat
        {
            ClientId = session?.ClientId ?? string.Empty,
            RoomId = session?.RoomId ?? string.Empty,
            Tag = "unity",
            ClientTimeMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()
        };

        /// <summary>使用当前连接发送一条心跳探测。</summary>
        private Task SendAsync(ClientHeartbeat heartbeat, CancellationToken token) =>
            _transport.SendAsync(RequestCode.Beat, ActionCode.Beat, heartbeat.ToByteArray(), token);

        /// <summary>只在本次探测发送并收到对应响应后安排下一次。异常由会话层关闭故障连接。</summary>
        private async Task RunAsync(Session session, CancellationToken token)
        {
            try
            {
                while (!token.IsCancellationRequested)
                {
                    await Task.Delay(_interval, token).ConfigureAwait(false);
                    token.ThrowIfCancellationRequested();
                    ClientHeartbeat request = CreateHeartbeat(session);
                    Interlocked.Exchange(ref session.SentAt, request.ClientTimeMs);
                    session.Pending = new TaskCompletionSource<ClientHeartbeat>(
                        TaskCreationOptions.RunContinuationsAsynchronously);
                    await RequestAwaiter<ClientHeartbeat>.WaitAsync(session.Pending.Task, _timeout, token,
                        ct => SendAsync(request, ct)).ConfigureAwait(false);
                    session.Pending = null;
                }
            }
            catch (Exception ex)
            {
                if (token.IsCancellationRequested)
                    return;
                ConnectionFailed?.Invoke(token);
                _mainThread.Post(() => Error?.Invoke(ex));
            }
        }

        /// <summary>只有本连接、对应时间戳的回包可让周期探测成功，手动心跳仍向主线程广播。</summary>
        private void OnResponse(ClientHeartbeat heartbeat, NetPacket packet)
        {
            Session session = Volatile.Read(ref _session);
            if (session != null && heartbeat.ClientId == session.ClientId && heartbeat.RoomId == session.RoomId)
            {
                if (heartbeat.Tag == RoundTag)
                {
                    // 必须在继续读下一包之前确认局号，不能等待异步发送任务恢复或主线程派发。
                    lock (session)
                    {
                        var pending = session.RoundReply;
                        if (ReferenceEquals(session, Volatile.Read(ref _session)) && pending != null &&
                            heartbeat.HasLocalRoundId && heartbeat.LocalRoundId == session.ExpectedRound &&
                            heartbeat.ClientTimeMs == Interlocked.Read(ref session.RoundSentAt) &&
                            pending.TrySetResult(heartbeat))
                            _rounds.ConfirmStart(heartbeat.LocalRoundId);
                    }
                }
                else if (heartbeat.ClientTimeMs == Interlocked.Read(ref session.SentAt))
                    session.Pending?.TrySetResult(heartbeat);
            }
            _mainThread.Post(() => HeartbeatReceived?.Invoke(heartbeat));
        }

        /// <summary>随网络客户端销毁释放探测任务。</summary>
        public void Dispose()
        {
            if (_rounds != null) _rounds.Changed -= ReportLocalRound;
            Stop();
        }
    }
}
