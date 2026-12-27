using System;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using ClientProtocol;
using Google.Protobuf;
using NUnit.Framework;
using WorldIsMine.Net.Config;
using WorldIsMine.Net.Protocol;
using WorldIsMine.Net.Runtime;
using WorldIsMine.Net.Services;
using WorldIsMine.Net.Transport;

namespace WorldIsMine.Net.Tests
{
    public sealed class AnchorSessionTests
    {
        /// <summary>验证同一连接必须收到配置，先到业务按序恢复，下一次连接不能继承旧就绪状态。</summary>
        [Test]
        public void Configuration_IsRequiredOnEveryBindAndBuffersEarlyTraffic()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                var dispatcher = new MainThreadDispatcher();
                using var client = CreateClient(listener, dispatcher);
                string gift = null;
                string observedTicket = null;
                byte[] bindBody = null;
                client.Player.PlayerGifted += msg => gift = msg.EventId;
                client.BindStarted += options => observedTicket = options.AuthTicket;
                client.PacketSent += packet =>
                {
                    if (packet.RequestCode == RequestCode.Bind)
                        bindBody = packet.Body;
                };
                using (var peer = BeginLogin(listener, client, out var start, true))
                {
                    Send(peer, RequestCode.Bind, Accepted());
                    Send(peer, RequestCode.S2CPlayerGift, new LivePlayerGiftNotify { EventId = "early" });
                    // 看到后续心跳回包，证明接收线程已经经过礼物帧。
                    bool beat = false;
                    client.Heartbeat.HeartbeatReceived += _ => beat = true;
                    Send(peer, RequestCode.Beat, new ClientHeartbeat { Tag = "before_config" });
                    Assert.IsTrue(SpinWait.SpinUntil(() => { dispatcher.Drain(); return beat && bindBody != null; }, 3000));
                    Assert.IsNull(gift);
                    Assert.IsFalse(start.IsCompleted);
                    Assert.IsFalse(client.IsGameConfigReady);
                    Assert.AreEqual(string.Empty, observedTicket);
                    Assert.IsEmpty(bindBody);
                    Send(peer, RequestCode.S2CGameConfig, FullConfig());
                    Assert.IsTrue(start.GetAwaiter().GetResult().Success);
                    dispatcher.Drain();
                    Assert.AreEqual("early", gift);
                    Assert.IsTrue(client.IsGameConfigReady);
                    client.CurrentGameConfig.Gifts.Clear();
                    Assert.AreEqual(1, client.CurrentGameConfig.Gifts.Count);
                    client.StopAsync().GetAwaiter().GetResult();
                }
                Assert.IsFalse(client.IsGameConfigReady);
                using var retryPeer = BeginLogin(listener, client, out var retry, true);
                Send(retryPeer, RequestCode.Bind, Accepted());
                var broken = FullConfig();
                broken.Version = "broken";
                broken.Soldiers[0].SkillIds[0] = 7;
                Send(retryPeer, RequestCode.S2CGameConfig, broken);
                Assert.Throws<InvalidDataException>(() => retry.GetAwaiter().GetResult());
                Assert.AreEqual("first", client.CurrentGameConfig.Version);
                Assert.IsFalse(client.IsGameConfigReady);
            }
            finally
            {
                listener.Stop();
            }
        }

        /// <summary>完整配置先解除暂存上限，查局完成前仍不能开推，单独的许可不能替代配置。</summary>
        [TestCase(true)]
        [TestCase(false)]
        public void LiveReady_RequiresConfigurationAndRecovery(bool sendConfig)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                var dispatcher = new MainThreadDispatcher();
                using var client = CreateClient(listener, dispatcher);
                using var peer = BeginLogin(listener, client, out var start, true);
                var bind = Accepted();
                bind.WaitForLiveReady = true;
                Send(peer, RequestCode.Bind, bind);
                if (sendConfig)
                {
                    int gifts = 0;
                    client.Player.PlayerGifted += _ => gifts++;
                    Send(peer, RequestCode.S2CGameConfig, FullConfig());
                    for (int i = 0; i < 128; i++)
                        Send(peer, RequestCode.S2CPlayerGift, new LivePlayerGiftNotify { EventId = i.ToString() });
                    Assert.IsTrue(SpinWait.SpinUntil(() => { dispatcher.Drain(); return gifts == 128; }, 3000));
                    Assert.IsFalse(start.IsCompleted);
                    Assert.IsFalse(client.IsGameConfigReady);
                }
                Send(peer, RequestCode.S2CGameConfig, new S2CGameConfigPush { LiveReadyOnly = true });
                if (sendConfig)
                    Assert.IsTrue(start.GetAwaiter().GetResult().Success && client.IsGameConfigReady);
                else
                    Assert.Throws<InvalidDataException>(() => start.GetAwaiter().GetResult());
            }
            finally { listener.Stop(); }
        }

        /// <summary>只有查局完成后才同步普通局，同一场重绑保留 ID。周期探测不得结束当前局。</summary>
        [Test]
        public void LocalRound_ReportsStartFinishAndRebindInOrder()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                var dispatcher = new MainThreadDispatcher();
                using var client = CreateClient(listener, dispatcher);
                var rounds = client.Player.LocalRounds;
                ClientHeartbeat ReadRound(TcpClient peer, string expected)
                {
                    var packet = ReadPacket(peer);
                    Assert.AreEqual(RequestCode.Beat, packet.RequestCode);
                    var heartbeat = ClientHeartbeat.Parser.ParseFrom(packet.Body);
                    Assert.AreEqual("local_round", heartbeat.Tag);
                    Assert.IsTrue(heartbeat.HasLocalRoundId);
                    Assert.AreEqual(expected, heartbeat.LocalRoundId);
                    return heartbeat;
                }
                void DrainThroughMarker(TcpClient peer)
                {
                    string marker = Guid.NewGuid().ToString("N");
                    bool reached = false;
                    void OnBeat(ClientHeartbeat beat) => reached |= beat.Tag == marker;
                    client.Heartbeat.HeartbeatReceived += OnBeat;
                    Send(peer, RequestCode.Beat, new ClientHeartbeat { Tag = marker });
                    Assert.IsTrue(SpinWait.SpinUntil(() => { dispatcher.Drain(); return reached; }, 3000));
                    client.Heartbeat.HeartbeatReceived -= OnBeat;
                }
                string original;
                using (var peer = BeginLogin(listener, client, out var start, true))
                {
                    var bind = Accepted();
                    bind.WaitForLiveReady = true;
                    Send(peer, RequestCode.Bind, bind);
                    Send(peer, RequestCode.S2CGameConfig, FullConfig());
                    Send(peer, RequestCode.S2CGameConfig, new S2CGameConfigPush { LiveReadyOnly = true });
                    Assert.IsTrue(start.GetAwaiter().GetResult().Success);
                    Send(peer, RequestCode.Beat, ReadRound(peer, ""));
                    Assert.IsTrue(rounds.RequestStart());
                    original = rounds.CurrentId;
                    var first = ReadRound(peer, original);
                    var stale = first.Clone();
                    stale.ClientTimeMs--;
                    Send(peer, RequestCode.Beat, stale);
                    stale = first.Clone();
                    stale.LocalRoundId = Guid.NewGuid().ToString("N");
                    Send(peer, RequestCode.Beat, stale);
                    DrainThroughMarker(peer);
                    Assert.IsFalse(rounds.TryStart());
                    Assert.IsFalse(rounds.RequestStart());
                    Assert.IsFalse(rounds.AcceptsSdkGift);
                    Send(peer, RequestCode.Beat, first);
                    DrainThroughMarker(peer);
                    Assert.IsTrue(rounds.TryStart());
                    Assert.IsTrue(rounds.AcceptsSdkGift);
                    client.Heartbeat.SendOnceAsync().GetAwaiter().GetResult();
                    Assert.IsFalse(ClientHeartbeat.Parser.ParseFrom(ReadPacket(peer).Body).HasLocalRoundId);
                    client.StopAsync().GetAwaiter().GetResult();
                }
                using (var peer = BeginLogin(listener, client, out var start, true))
                {
                    var bind = Accepted();
                    bind.WaitForLiveReady = true;
                    Send(peer, RequestCode.Bind, bind);
                    Send(peer, RequestCode.S2CGameConfig, FullConfig());
                    bool seen = false;
                    client.Heartbeat.HeartbeatReceived += x => seen |= x.Tag == "before_ready";
                    Send(peer, RequestCode.Beat, new ClientHeartbeat { Tag = "before_ready" });
                    Assert.IsTrue(SpinWait.SpinUntil(() => { dispatcher.Drain(); return seen; }, 3000));
                    Assert.IsFalse(peer.GetStream().DataAvailable);
                    Send(peer, RequestCode.S2CGameConfig, new S2CGameConfigPush { LiveReadyOnly = true });
                    Assert.IsTrue(start.GetAwaiter().GetResult().Success);
                    Send(peer, RequestCode.Beat, ReadRound(peer, original));
                    DrainThroughMarker(peer);
                    Assert.IsFalse(rounds.TryStart(), "同局重绑不能重复启动");
                    Assert.IsTrue(rounds.AcceptsSdkGift);
                    rounds.Finish();
                    Assert.IsTrue(rounds.RequestStart());
                    var finish = ReadRound(peer, "");
                    Assert.AreNotEqual(original, rounds.CurrentId);
                    Assert.IsFalse(peer.GetStream().DataAvailable);
                    Assert.IsFalse(rounds.TryStart(), "上一局结束回执尚未收到");
                    Send(peer, RequestCode.Beat, finish);
                    var next = ReadRound(peer, rounds.CurrentId);
                    Send(peer, RequestCode.Beat, finish);
                    LocalGiftRounds.Receipt early = default, firstGift = default;
                    client.Player.GiftReceived += (gift, receipt) =>
                    {
                        if (gift.EventId == "early") early = receipt;
                        if (gift.EventId == "first") firstGift = receipt;
                    };
                    void Gift(string id) => Send(peer, RequestCode.S2CPlayerGift, new LivePlayerGiftNotify
                        { EventId = id, LocalRoundId = next.LocalRoundId });
                    Gift("early");
                    DrainThroughMarker(peer);
                    Assert.IsFalse(rounds.TryStart(), "迟到的结束回执不能启动新局");
                    Send(peer, RequestCode.Beat, next);
                    Gift("first");
                    Send(peer, RequestCode.Beat, next);
                    DrainThroughMarker(peer);
                    Assert.IsFalse(rounds.CanDeliver(firstGift));
                    Assert.IsTrue(rounds.TryStart());
                    Assert.IsFalse(rounds.TryStart());
                    Assert.IsFalse(rounds.CanDeliver(early));
                    Assert.IsTrue(rounds.CanDeliver(firstGift));
                }
            }
            finally { listener.Stop(); }
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LocalRound_MissingAcknowledgementClosesOnlyTheCurrentConnection(bool opening)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                var dispatcher = new MainThreadDispatcher();
                using var client = new NetworkClient(new NetworkConfig
                {
                    TransportMode = NetworkTransportMode.Tcp,
                    Port = ((IPEndPoint)listener.LocalEndpoint).Port,
                    RequestTimeoutSeconds = 1
                }, dispatcher);
                using var peer = BeginLogin(listener, client, out var start, true);
                var bind = Accepted();
                bind.WaitForLiveReady = true;
                Send(peer, RequestCode.Bind, bind);
                Send(peer, RequestCode.S2CGameConfig, FullConfig());
                Send(peer, RequestCode.S2CGameConfig, new S2CGameConfigPush { LiveReadyOnly = true });
                Assert.IsTrue(start.GetAwaiter().GetResult().Success);
                var signal = ClientHeartbeat.Parser.ParseFrom(ReadPacket(peer).Body);
                Assert.IsTrue(signal.HasLocalRoundId);
                var rounds = client.Player.LocalRounds;
                if (opening)
                {
                    Send(peer, RequestCode.Beat, signal);
                    Assert.IsTrue(rounds.RequestStart());
                    signal = ClientHeartbeat.Parser.ParseFrom(ReadPacket(peer).Body);
                    Assert.AreEqual(rounds.CurrentId, signal.LocalRoundId);
                }
                // 主服拒绝时仍回显时间戳，缺失局号不能算作开局或结束确认。
                signal.ClearLocalRoundId();
                Send(peer, RequestCode.Beat, signal);
                Assert.IsTrue(SpinWait.SpinUntil(() => client.State != TransportState.Connected, 3000));
                Assert.IsFalse(rounds.TryStart());
                Assert.IsFalse(rounds.AcceptsSdkGift);
                if (!opening) return;
                string pending = rounds.CurrentId;
                client.StopAsync().GetAwaiter().GetResult();
                using var rebound = BeginLogin(listener, client, out var retry, true);
                Send(rebound, RequestCode.Bind, bind);
                Send(rebound, RequestCode.S2CGameConfig, FullConfig());
                Send(rebound, RequestCode.S2CGameConfig, new S2CGameConfigPush { LiveReadyOnly = true });
                Assert.IsTrue(retry.GetAwaiter().GetResult().Success);
                var repeated = ClientHeartbeat.Parser.ParseFrom(ReadPacket(rebound).Body);
                Assert.AreEqual(pending, repeated.LocalRoundId);
                Assert.IsFalse(rounds.TryStart());
                Send(rebound, RequestCode.Beat, repeated);
                Assert.IsTrue(SpinWait.SpinUntil(rounds.TryStart, 3000));
                Assert.IsFalse(rounds.TryStart());
            }
            finally { listener.Stop(); }
        }

        /// <summary>礼物到达后延迟一帧处理，普通断流仍能确认，撤权、顶号、换房时拒绝履约。</summary>
        [TestCase("disconnect", true)]
        [TestCase("session_replaced", false)]
        [TestCase("auth_ticket_revoked", false)]
        [TestCase("room_changed", false)]
        public void QueuedGifts_RequireSameLiveSessionAfterDisconnect(string reason, bool expected)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                var dispatcher = new MainThreadDispatcher();
                using var client = CreateClient(listener, dispatcher);
                using var lifetime = new CancellationTokenSource();
                BindOptions identity = null;
                bool? local = null, pk = null, opponent = null;
                bool CanConfirm(string roomId) =>
                    NetworkRuntime.CanConfirmGift(identity, client.LastStartResult, lifetime.Token, roomId);
                client.BindStarted += bind => identity = bind;
                client.Player.PlayerGifted += gift => local = CanConfirm(gift.RoomId);
                client.Pk.SyncCommandReceived += command =>
                {
                    if (command.EventId == "home") pk = CanConfirm(command.Gift.SourceRoomId);
                    else opponent = CanConfirm(command.Gift.SourceRoomId);
                };

                using var peer = BeginLogin(listener, client, out var start, true);
                Send(peer, RequestCode.Bind, Accepted());
                Send(peer, RequestCode.S2CGameConfig, FullConfig());
                Assert.IsTrue(start.GetAwaiter().GetResult().Success);
                Send(peer, RequestCode.S2CPlayerGift, new LivePlayerGiftNotify
                    { EventId = "local", RoomId = "room", GiftCount = 1 });
                Send(peer, RequestCode.S2CPkSync, new SyncCommand
                    { EventId = "home", Gift = new GiftSyncPayload { SourceRoomId = "room", GiftCount = 1 } });
                Send(peer, RequestCode.S2CPkSync, new SyncCommand
                    { EventId = "away", Gift = new GiftSyncPayload { SourceRoomId = "other", GiftCount = 1 } });
                if (reason == "room_changed")
                    lifetime.Cancel();
                if (reason == "session_replaced" || reason == "auth_ticket_revoked")
                    Send(peer, RequestCode.Bind, new ClientBindResponse { Reason = reason });
                else
                    peer.Client.Shutdown(SocketShutdown.Send);
                Assert.IsTrue(SpinWait.SpinUntil(() => client.State == TransportState.Disconnected, 3000));
                Assert.IsFalse(client.IsGameConfigReady);
                dispatcher.Drain();
                Assert.AreEqual(expected, local);
                Assert.AreEqual(expected, pk);
                Assert.AreEqual(false, opponent);
                identity.AnchorId = "another-anchor";
                Assert.IsFalse(CanConfirm("room"));
            }
            finally
            {
                listener.Stop();
            }
        }

        /// <summary>旧会话的顶号信号已经被接收线程处理。主线程晚于新会话恢复时，不再清空新连接。</summary>
        [Test]
        public void QueuedRevocation_DoesNotTerminateFreshBinding()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                var dispatcher = new MainThreadDispatcher();
                using var client = CreateClient(listener, dispatcher);
                int terminations = 0;
                client.SessionTerminated += _ => terminations++;
                using (var peer = BeginLogin(listener, client, out var start, true))
                {
                    Send(peer, RequestCode.Bind, Accepted());
                    Send(peer, RequestCode.S2CGameConfig, FullConfig());
                    Assert.IsTrue(start.GetAwaiter().GetResult().Success);
                    Send(peer, RequestCode.Bind, new ClientBindResponse { Reason = "session_replaced" });
                    Assert.IsTrue(SpinWait.SpinUntil(() => client.State == TransportState.Disconnected, 3000));
                    Assert.AreEqual("session_replaced", client.LastStartResult.Reason);
                }
                using var next = BeginLogin(listener, client, out var retry, true);
                Send(next, RequestCode.Bind, Accepted());
                Send(next, RequestCode.S2CGameConfig, FullConfig());
                Assert.IsTrue(retry.GetAwaiter().GetResult().Success);
                dispatcher.Drain();
                Assert.AreEqual(0, terminations);
                Assert.IsTrue(client.IsGameConfigReady);
            }
            finally
            {
                listener.Stop();
            }
        }

        /// <summary>配置等待过程中终止会话、错误身份、无效配置和超时均禁止进入就绪状态。</summary>
        [TestCase("terminal")]
        [TestCase("wrong_room")]
        [TestCase("timeout")]
        [TestCase("malformed")]
        [TestCase("overflow")]
        public void Configuration_StopsOnInvalidSessionOrConfiguration(string scenario)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                using var client = CreateClient(listener, new MainThreadDispatcher());
                using var peer = BeginLogin(listener, client, out var start, true);
                var response = Accepted();
                if (scenario == "wrong_room")
                    response.RoomId = "another-room";
                Send(peer, RequestCode.Bind, response);
                if (scenario == "terminal")
                {
                    Send(peer, RequestCode.Bind, new ClientBindResponse { Reason = "session_replaced" });
                    Assert.AreEqual("session_replaced", start.GetAwaiter().GetResult().Reason);
                }
                else if (scenario == "timeout")
                {
                    Assert.Throws<TimeoutException>(() => start.GetAwaiter().GetResult());
                }
                else if (scenario == "overflow")
                {
                    // 缓存溢出属于可重连的网络异常，不能被当成配置格式错误终止本场直播。
                    for (int i = 0; i < 65; i++)
                        Send(peer, RequestCode.S2CPlayerGift, new LivePlayerGiftNotify { EventId = i.ToString() });
                    Assert.Throws<IOException>(() => start.GetAwaiter().GetResult());
                }
                else
                {
                    if (scenario == "malformed")
                    {
                        byte[] frame = PacketCodec.Encode(RequestCode.S2CGameConfig, ActionCode.None, 2, new byte[] { 0x0a, 0x13 });
                        peer.GetStream().Write(frame, 0, frame.Length);
                    }
                    Assert.Throws<InvalidDataException>(() => start.GetAwaiter().GetResult());
                }
                Assert.IsFalse(client.IsGameConfigReady);
                Assert.IsNull(client.CurrentGameConfig);
            }
            finally
            {
                listener.Stop();
            }
        }

        /// <summary>主服允许可选表为空，但礼物表必须非空，引用缺失时仍拒绝整份配置。</summary>
        [Test]
        public void Configuration_EmptyOptionalTablesStillRequireValidReferences()
        {
            var config = new S2CGameConfigPush { Version = "minimal" };
            Assert.Throws<InvalidDataException>(() => GameConfigValidator.Validate(config, "dy"));
            config.Gifts.Add(FullConfig().Gifts[0]);
            Assert.DoesNotThrow(() => GameConfigValidator.Validate(config, "dy"));
            config.Soldiers.Add(FullConfig().Soldiers[0]);
            Assert.Throws<InvalidDataException>(() => GameConfigValidator.Validate(config, "dy"));
            config.Skills.Add(FullConfig().Skills[0]);
            Assert.Throws<InvalidDataException>(() => GameConfigValidator.Validate(config, "dy"));
        }

        /// <summary>模拟故障网络，写入始终挂起并且不响应取消。</summary>
        private sealed class StalledTransport : ITransport
        {
            public readonly TaskCompletionSource<long> Write = new TaskCompletionSource<long>(
                TaskCreationOptions.RunContinuationsAsynchronously);
            public TransportState State => TransportState.Connected;
            public event Action<TransportState> StateChanged { add { } remove { } }
            public event Action<NetPacket> PacketSent { add { } remove { } }
            public event Action<NetPacket> PacketReceived { add { } remove { } }
            public event Action<Exception> Error { add { } remove { } }

            /// <summary>将写入交给用例延后完成。</summary>
            public Task<long> SendAsync(RequestCode requestCode, ActionCode actionCode, byte[] body,
                CancellationToken cancellationToken = default) => Write.Task;

            /// <summary>模拟传输层不主动断开。</summary>
            public void DisconnectAfterPacket() { }

            /// <summary>释放写入等待。</summary>
            public Task StopAsync()
            {
                Write.TrySetCanceled();
                return Task.CompletedTask;
            }

            /// <summary>测试退出时释放挂起任务。</summary>
            public void Dispose() => StopAsync();
        }

        /// <summary>绑定与心跳的超时窗口均从实际调用发包前开始。</summary>
        [Test]
        public void LoginAndHeartbeat_TimeoutEvenWhenWriteNeverReturns()
        {
            using var transport = new StalledTransport();
            var dispatcher = new MainThreadDispatcher();
            var router = new MessageRouter();
            var timeout = TimeSpan.FromMilliseconds(100);
            var bind = new BindService(transport, router, dispatcher, timeout);
            var login = bind.BindAsync(new BindOptions { AnchorId = "anchor", RoomId = "room" });
            Assert.IsTrue(SpinWait.SpinUntil(() => login.IsCompleted, 3000));
            Assert.Throws<TimeoutException>(() => login.GetAwaiter().GetResult());
            using var heartbeat = new HeartbeatService(transport, router, dispatcher, timeout, timeout);
            Exception failure = null;
            heartbeat.Error += ex => failure = ex;
            heartbeat.Start("anchor", "room");
            Assert.IsTrue(SpinWait.SpinUntil(() => { dispatcher.Drain(); return failure != null; }, 3000));
            Assert.IsInstanceOf<TimeoutException>(failure);
            Assert.IsFalse(transport.Write.Task.IsCompleted);
        }

        /// <summary>覆盖跨平台、重复礼物编号、无穷价格和无效引用。</summary>
        [Test]
        public void Configuration_RejectsForeignDuplicateOrInvalidRows()
        {
            var config = FullConfig();
            Assert.DoesNotThrow(() => GameConfigValidator.Validate(config, "dy"));
            Assert.Throws<InvalidDataException>(() => GameConfigValidator.Validate(config, "ks"));
            config.Gifts.Add(config.Gifts[0].Clone());
            Assert.Throws<InvalidDataException>(() => GameConfigValidator.Validate(config, "dy"));
            config = FullConfig();
            config.Gifts[0].Cost = float.PositiveInfinity;
            Assert.Throws<InvalidDataException>(() => GameConfigValidator.Validate(config, "dy"));
            config = FullConfig();
            config.Skills[0].FlyObjectId = 98;
            Assert.Throws<InvalidDataException>(() => GameConfigValidator.Validate(config, "dy"));
        }

        /// <summary>构造用于隔离测试的网络客户端。</summary>
        private static NetworkClient CreateClient(TcpListener listener, MainThreadDispatcher dispatcher) =>
            new NetworkClient(new NetworkConfig
            {
                TransportMode = NetworkTransportMode.Tcp,
                Port = ((IPEndPoint)listener.LocalEndpoint).Port,
                RequestTimeoutSeconds = 3
            }, dispatcher);

        /// <summary>与本测试绑定身份一致的主服成功回包。</summary>
        private static ClientBindResponse Accepted() => new ClientBindResponse
        {
            Accepted = true, AnchorId = "anchor", Platform = "dy", RoomId = "room"
        };

        /// <summary>六张表各配置一行，构成最小可用且引用闭合的快照。</summary>
        internal static S2CGameConfigPush FullConfig() => new S2CGameConfigPush
        {
            Version = "first",
            Gifts = { new GameGiftConfig { Id = 1, Name = "礼物", Platform = "dy" } },
            Equipments = { new GameEquipmentConfig { Id = 1, Name = "装备", Platform = "dy" } },
            Buffs = { new GameBuffConfig { Id = 1, Name = "增益", Platform = "dy" } },
            FlyObjects = { new GameFlyObjectConfig { Id = 1 } },
            Skills = { new GameSkillConfig { Id = 1, FlyObjectId = 1 } },
            Soldiers = { new GameSoldierConfig { Id = 1, Hp = 1, SkillIds = { 1 } } }
        };

        [TestCase("account_banned", false)]
        [TestCase("auth_ticket_revoked", false)]
        [TestCase("auth_identity_mismatch", false)]
        [TestCase("account_banned", true)]
        [TestCase("session_kicked", true)]
        [TestCase("session_replaced", true)]
        public void TerminalBind_StopsSessionAndAllowsFreshLogin(string reason, bool online)
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            try
            {
                var config = new NetworkConfig
                {
                    TransportMode = NetworkTransportMode.Tcp,
                    Port = ((IPEndPoint)listener.LocalEndpoint).Port,
                    RequestTimeoutSeconds = 3
                };
                var dispatcher = new MainThreadDispatcher();
                using var client = new NetworkClient(config, dispatcher);
                AnchorSessionStartResult terminated = null;
                int notifications = 0;
                client.SessionTerminated += result =>
                {
                    terminated = result;
                    notifications++;
                };
                Exception error = null;
                client.Error += ex => error = ex;

                using var peer = BeginLogin(listener, client, out var start);
                if (online)
                {
                    AcceptLogin(peer, start);
                    Send(peer, RequestCode.S2CPkStart, new PKStartClientResponse
                    {
                        Accepted = true,
                        Snapshot = new SessionSnapshot { SessionId = "running" }
                    });
                    Assert.IsTrue(SpinWait.SpinUntil(() => client.Pk.CurrentSession != null, 3000));
                }

                Send(peer, RequestCode.Bind, new ClientBindResponse { Accepted = false, Reason = reason });
                Assert.IsTrue(SpinWait.SpinUntil(() => client.State == TransportState.Disconnected, 3000));
                Assert.IsNull(client.Pk.CurrentSession);
                Assert.IsFalse(client.LastStartResult.Success);
                Assert.AreEqual(reason, client.LastStartResult.Reason);
                if (!online)
                    Assert.AreEqual(reason, start.GetAwaiter().GetResult().Reason);

                Assert.IsNull(terminated);
                dispatcher.Drain();
                Assert.AreEqual(1, notifications);
                Assert.AreEqual(reason, terminated.Reason);
                Assert.IsNotEmpty(terminated.TerminationMessage);
                Assert.IsNull(error);

                using var next = BeginLogin(listener, client, out var retry);
                AcceptLogin(next, retry);
                Assert.IsTrue(client.LastStartResult.Success);
                Assert.IsNull(client.LastStartResult.TerminationMessage);
                client.StopAsync().GetAwaiter().GetResult();
            }
            finally
            {
                listener.Stop();
            }
        }

        [Test]
        public void AnchorCannotRequestPkForfeit()
        {
            Assert.IsNull(typeof(PkService).GetMethod("EndAsync"));
            Assert.IsNull(typeof(NetworkRuntime).GetMethod("EndPkAsync"));
        }

        /// <summary>验证双栈 NetworkConfig 默认启用公网 WSS 模式，支持空地址回退，并严格校验 ws/wss 协议头。</summary>
        [Test]
        public void NetworkConfig_DefaultsToWebSocketAndValidatesWebSocketUrl()
        {
            var defaultConfig = new NetworkConfig();
            Assert.AreEqual(NetworkTransportMode.WebSocket, defaultConfig.TransportMode);
            Assert.AreEqual(NetworkConfig.DefaultWebSocketUrl, defaultConfig.GetEffectiveWebSocketUrl());
            Assert.DoesNotThrow(() => defaultConfig.Validate());

            var legacyEmptyUrl = new NetworkConfig
            {
                TransportMode = NetworkTransportMode.WebSocket,
                WebSocketUrl = string.Empty
            };
            Assert.AreEqual(NetworkConfig.DefaultWebSocketUrl, legacyEmptyUrl.GetEffectiveWebSocketUrl());
            Assert.DoesNotThrow(() => legacyEmptyUrl.Validate());

            var invalidHttp = new NetworkConfig
            {
                TransportMode = NetworkTransportMode.WebSocket,
                WebSocketUrl = "https://skbz.cgtrow.cn/ws"
            };
            Assert.Throws<InvalidOperationException>(() => invalidHttp.Validate());
        }

        private static TcpClient BeginLogin(
            TcpListener listener, NetworkClient client, out Task<AnchorSessionStartResult> start,
            bool requireConfig = false)
        {
            var bind = new BindOptions { AnchorId = "anchor", RoomId = "room", AuthTicket = "test-ticket" };
            start = requireConfig ? client.ConnectAndConfigureAsync(bind) : client.ConnectAndBindAsync(bind);
            var accept = listener.AcceptTcpClientAsync();
            Assert.IsTrue(accept.Wait(3000));
            TcpClient peer = accept.Result;
            peer.ReceiveTimeout = 3000;
            NetPacket packet = ReadPacket(peer);
            Assert.AreEqual(RequestCode.Bind, packet.RequestCode);
            Assert.AreEqual(bind.AuthTicket, ClientBindRequest.Parser.ParseFrom(packet.Body).AuthTicket);
            return peer;
        }

        private static NetPacket ReadPacket(TcpClient peer)
        {
            var reader = new PacketReader();
            byte[] buffer = new byte[512];
            NetPacket packet;
            PacketReadStatus status;
            do
            {
                int count = peer.GetStream().Read(buffer, 0, buffer.Length);
                Assert.Greater(count, 0);
                reader.Append(buffer, 0, count);
                status = reader.TryRead(out packet);
            } while (status == PacketReadStatus.NeedMoreData);

            Assert.AreEqual(PacketReadStatus.Success, status);
            return packet;
        }

        private static void AcceptLogin(TcpClient peer, Task<AnchorSessionStartResult> start)
        {
            Send(peer, RequestCode.Bind, new ClientBindResponse
            {
                Accepted = true,
                AnchorId = "anchor",
                RoomId = "room"
            });
            Assert.IsTrue(start.GetAwaiter().GetResult().Success);
        }

        private static void Send(TcpClient peer, RequestCode route, IMessage message)
        {
            byte[] frame = PacketCodec.Encode(route, ActionCode.None, 1, message.ToByteArray());
            peer.GetStream().Write(frame, 0, frame.Length);
        }
    }
}
