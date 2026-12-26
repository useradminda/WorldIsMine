using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ClientProtocol;
using Google.Protobuf;
using NUnit.Framework;
using PlayerProtocol;
using WorldIsMine.Net.Config;
using WorldIsMine.Net.Protocol;
using WorldIsMine.Net.Runtime;
using WorldIsMine.Net.Services;
using WorldIsMine.Net.Transport;

namespace WorldIsMine.Net.Tests
{
    /// <summary>
    /// Unity 客户端 WebSocket (ws/wss) 双栈全功能测试套件。
    /// 覆盖默认 WSS 配置、二进制分片与粘包拆包、主播登录/心跳/封号踢线顶号重连、
    /// 直播玩家进房/选阵营/送礼/离房、装备 GM 全流程、PK 匹配/直连/刷兵榜单/技能幂等/断流重连快照恢复，
    /// 以及运行期 WSS 与 TCP 动态热切换。
    /// </summary>
    public sealed class WebSocketFullChainTests
    {
        /// <summary>验证 NetworkConfig 默认采用 WebSocket 模式，且旧场景空地址可自动回退至默认公网 WSS 地址。</summary>
        [Test]
        public void DefaultConfig_UsesWebSocket_AndFallsBackWhenUrlEmpty()
        {
            var cfg = new NetworkConfig();
            Assert.AreEqual(NetworkTransportMode.WebSocket, cfg.TransportMode);
            Assert.AreEqual(NetworkConfig.DefaultWebSocketUrl, cfg.GetEffectiveWebSocketUrl());
            Assert.AreEqual(NetworkConfig.DefaultWebSocketUrl, cfg.GetEndpointSummary());
            Assert.DoesNotThrow(() => cfg.Validate());

            cfg.WebSocketUrl = "   ";
            Assert.AreEqual(NetworkConfig.DefaultWebSocketUrl, cfg.GetEffectiveWebSocketUrl());
            Assert.DoesNotThrow(() => cfg.Validate());

            cfg.TransportMode = NetworkTransportMode.Tcp;
            Assert.AreEqual("tcp://127.0.0.1:30017", cfg.GetEndpointSummary());
            Assert.DoesNotThrow(() => cfg.Validate());
        }

        /// <summary>验证 WebSocketTransport 可正确重组跨帧分片与单帧多包（粘包）的 20 字节头二进制协议流。</summary>
        [Test]
        public void WebSocketTransport_ReassemblesFragmentedAndStickyBinaryFrames()
        {
            using var wsServer = new LoopbackWebSocketServer();
            using var transport = new WebSocketTransport();
            var received = new List<NetPacket>();
            Exception transportError = null;
            transport.PacketReceived += packet =>
            {
                lock (received)
                    received.Add(packet);
            };
            transport.Error += ex => transportError = ex;

            Task connectTask = transport.ConnectAsync(wsServer.Uri, TimeSpan.FromSeconds(3));
            using LoopbackWebSocketPeer peer = wsServer.AcceptPeer();
            connectTask.GetAwaiter().GetResult();
            Assert.AreEqual(TransportState.Connected, transport.State);

            byte[] frame1 = PacketCodec.Encode(
                RequestCode.Beat,
                ActionCode.None,
                101,
                new ClientHeartbeat { Tag = "sticky-1", ServerTimeMs = 1001 }.ToByteArray());
            byte[] frame2 = PacketCodec.Encode(
                RequestCode.Beat,
                ActionCode.None,
                102,
                new ClientHeartbeat { Tag = "sticky-2", ServerTimeMs = 1002 }.ToByteArray());

            // 1. 单条 WebSocket Binary 消息内粘合两个完整协议包
            byte[] sticky = new byte[frame1.Length + frame2.Length];
            Buffer.BlockCopy(frame1, 0, sticky, 0, frame1.Length);
            Buffer.BlockCopy(frame2, 0, sticky, frame1.Length, frame2.Length);
            peer.SendRawBinaryFrame(sticky);

            // 2. 将单个较大协议包拆成 3 段独立 WebSocket 二进制帧发送（覆盖包头被切断与消息体跨帧）
            byte[] largeBody = new LivePlayerEnterNotify
            {
                RoomId = "room_frag",
                FirstEnter = true,
                Player = new PlayerSnapshot { PlayerId = 888, Nickname = new string('甲', 600) }
            }.ToByteArray();
            byte[] frame3 = PacketCodec.Encode(RequestCode.S2CPlayerEnter, ActionCode.None, 103, largeBody);
            byte[] partA = new byte[7];
            byte[] partB = new byte[19];
            byte[] partC = new byte[frame3.Length - 26];
            Buffer.BlockCopy(frame3, 0, partA, 0, partA.Length);
            Buffer.BlockCopy(frame3, 7, partB, 0, partB.Length);
            Buffer.BlockCopy(frame3, 26, partC, 0, partC.Length);
            peer.SendRawBinaryFrame(partA);
            peer.SendRawBinaryFrame(partB);
            peer.SendRawBinaryFrame(partC);

            Assert.IsTrue(SpinWait.SpinUntil(() =>
            {
                lock (received)
                    return received.Count == 3;
            }, 3000));

            Assert.IsNull(transportError);
            Assert.AreEqual("sticky-1", ClientHeartbeat.Parser.ParseFrom(received[0].Body).Tag);
            Assert.AreEqual("sticky-2", ClientHeartbeat.Parser.ParseFrom(received[1].Body).Tag);
            Assert.AreEqual(888UL, LivePlayerEnterNotify.Parser.ParseFrom(received[2].Body).Player.PlayerId);
            transport.StopAsync().GetAwaiter().GetResult();
        }

        /// <summary>绑定和配置在同一 WebSocket 帧到达时仍按顺序处理，配置未就绪不能提前放行。</summary>
        [Test]
        public void WebSocketSession_BindAndConfigInOneFrame_UsesNewSnapshot()
        {
            using var server = new LoopbackWebSocketServer();
            var dispatcher = new MainThreadDispatcher();
            using var client = new NetworkClient(new NetworkConfig
            {
                TransportMode = NetworkTransportMode.WebSocket, WebSocketUrl = server.Uri.ToString(),
                RequestTimeoutSeconds = 3
            }, dispatcher);
            Task<AnchorSessionStartResult> login = client.ConnectAndConfigureAsync(new BindOptions
            {
                AnchorId = "anchor", Platform = "dy", RoomId = "9007199254740993", AuthTicket = "sample"
            });
            using var peer = server.AcceptPeer();
            var bind = ClientBindRequest.Parser.ParseFrom(peer.ReadPacket().Body);
            Assert.AreEqual("9007199254740993", bind.RoomId);
            Assert.AreEqual("sample", bind.AuthTicket);
            byte[] ack = PacketCodec.Encode(RequestCode.Bind, ActionCode.None, 1, new ClientBindResponse
            {
                Accepted = true, RoomId = bind.RoomId, AnchorId = bind.AnchorId, Platform = bind.Platform
            }.ToByteArray());
            byte[] config = PacketCodec.Encode((RequestCode)21100, ActionCode.None, 2,
                AnchorSessionTests.FullConfig().ToByteArray());
            var joined = new byte[ack.Length + config.Length];
            Buffer.BlockCopy(ack, 0, joined, 0, ack.Length);
            Buffer.BlockCopy(config, 0, joined, ack.Length, config.Length);
            peer.SendRawBinaryFrame(joined);
            Assert.IsTrue(login.GetAwaiter().GetResult().Success);
            Assert.IsTrue(client.IsGameConfigReady);
            Assert.AreEqual("first", client.CurrentGameConfig.Version);
            client.StopAsync().GetAwaiter().GetResult();
            Assert.IsFalse(client.IsGameConfigReady);
        }

        /// <summary>旧心跳回包不能冒充本轮回复。对端仍保持连接时也能发现断流，随后允许同房重新登录。</summary>
        [Test]
        public void WebSocketSession_StaleHeartbeatDoesNotKeepHalfOpenConnectionAlive()
        {
            using var server = new LoopbackWebSocketServer();
            var dispatcher = new MainThreadDispatcher();
            using var client = new NetworkClient(new NetworkConfig
            {
                WebSocketUrl = server.Uri.ToString(), RequestTimeoutSeconds = 1, HeartbeatIntervalSeconds = 1
            }, dispatcher);
            int terminations = 0;
            Exception failure = null;
            client.SessionTerminated += _ => terminations++;
            client.Heartbeat.Error += ex => failure = ex;
            using (var peer = BeginWsLogin(server, client, "first", out var login))
            {
                AcceptWsLogin(peer, login);
                var first = ClientHeartbeat.Parser.ParseFrom(peer.ReadPacket().Body);
                peer.SendPacket(RequestCode.Beat, first);
                var second = ClientHeartbeat.Parser.ParseFrom(peer.ReadPacket().Body);
                Assert.AreNotEqual(first.ClientTimeMs, second.ClientTimeMs);
                peer.SendPacket(RequestCode.Beat, first);
                // 不驱动 Unity 主线程队列，收包与超时仍独立运转。
                Assert.IsTrue(SpinWait.SpinUntil(() => client.State == TransportState.Stopped, 5000));
                Assert.IsTrue(SpinWait.SpinUntil(() => { dispatcher.Drain(); return failure != null; }, 3000));
                Assert.IsInstanceOf<TimeoutException>(failure);
                Assert.AreEqual(0, terminations);
                Assert.IsTrue(client.LastStartResult.Success);
            }
            using var next = BeginWsLogin(server, client, "fresh", out var retry);
            AcceptWsLogin(next, retry);
            Assert.AreEqual(TransportState.Connected, client.State);
            client.StopAsync().GetAwaiter().GetResult();
        }

        /// <summary>验证 WebSocket 模式下的主播登录、心跳往返、封禁/踢线/顶号终止通知及断线后重新登录。</summary>
        [TestCase("account_banned", false)]
        [TestCase("auth_ticket_revoked", false)]
        [TestCase("auth_identity_mismatch", false)]
        [TestCase("account_banned", true)]
        [TestCase("session_kicked", true)]
        [TestCase("session_replaced", true)]
        public void WebSocketSession_Bind_Heartbeat_TerminalStop_AndFreshRelogin(string reason, bool online)
        {
            using var wsServer = new LoopbackWebSocketServer();
            var config = new NetworkConfig
            {
                TransportMode = NetworkTransportMode.WebSocket,
                WebSocketUrl = wsServer.Uri.ToString(),
                RequestTimeoutSeconds = 3f,
                HeartbeatIntervalSeconds = 60f
            };
            var dispatcher = new MainThreadDispatcher();
            using var client = new NetworkClient(config, dispatcher);

            AnchorSessionStartResult terminated = null;
            int terminatedCount = 0;
            ClientHeartbeat lastBeat = null;
            Exception clientError = null;

            client.SessionTerminated += res =>
            {
                terminated = res;
                terminatedCount++;
            };
            client.Heartbeat.HeartbeatReceived += beat => lastBeat = beat;
            client.Error += ex => clientError = ex;

            using (LoopbackWebSocketPeer peer = BeginWsLogin(wsServer, client, string.Empty, out Task<AnchorSessionStartResult> startTask))
            {
                if (online)
                {
                    AcceptWsLogin(peer, startTask);

                    client.Heartbeat.SendOnceAsync().GetAwaiter().GetResult();
                    NetPacket beatReq = peer.ReadPacket();
                    Assert.AreEqual(RequestCode.Beat, beatReq.RequestCode);
                    ClientHeartbeat parsedBeat = ClientHeartbeat.Parser.ParseFrom(beatReq.Body);
                    parsedBeat.ServerTimeMs = 1798200000123L;
                    peer.SendPacket(RequestCode.Beat, parsedBeat);
                    Assert.IsTrue(SpinWait.SpinUntil(() =>
                    {
                        dispatcher.Drain();
                        return lastBeat != null;
                    }, 3000));
                    Assert.AreEqual(1798200000123L, lastBeat.ServerTimeMs);
                }

                peer.SendPacket(RequestCode.Bind, new ClientBindResponse { Accepted = false, Reason = reason });
                Assert.IsTrue(SpinWait.SpinUntil(() => client.State == TransportState.Disconnected, 3000));
                if (!online)
                    Assert.AreEqual(reason, startTask.GetAwaiter().GetResult().Reason);

                dispatcher.Drain();
                Assert.AreEqual(1, terminatedCount);
                Assert.AreEqual(reason, terminated.Reason);
                Assert.IsNotEmpty(terminated.TerminationMessage);
                Assert.IsNull(clientError);
            }

            using (LoopbackWebSocketPeer nextPeer = BeginWsLogin(wsServer, client, "relogin-ticket", out Task<AnchorSessionStartResult> retryTask))
            {
                AcceptWsLogin(nextPeer, retryTask);
                Assert.IsTrue(client.LastStartResult.Success);
                client.StopAsync().GetAwaiter().GetResult();
            }
        }

        /// <summary>验证 WebSocket 模式下直播玩家模拟请求（进房/选阵营/送礼）与玩家进房、阵营、礼物刷兵、离房事件全链路。</summary>
        [Test]
        public void WebSocketSession_LiveTest_And_PlayerService_AllEvents()
        {
            using var wsServer = new LoopbackWebSocketServer();
            var dispatcher = new MainThreadDispatcher();
            using var client = CreateConnectedWsClient(wsServer, dispatcher, out LoopbackWebSocketPeer peer);
            using (peer)
            {
                LiveClientTestResponse lastTestAck = null;
                LivePlayerEnterNotify entered = null;
                LivePlayerCampSelectedNotify campSelected = null;
                LivePlayerGiftNotify gifted = null;
                LivePlayerLeaveNotify left = null;

                client.LiveTest.ResponseReceived += r => lastTestAck = r;
                client.Player.PlayerEntered += n => entered = n;
                client.Player.PlayerCampSelected += n => campSelected = n;
                client.Player.PlayerGifted += n => gifted = n;
                client.Player.PlayerLeft += n => left = n;

                // 1. 模拟玩家进房 + S2C_PlayerEnter（带初始兵种模块）
                client.LiveTest.SendAsync(new LiveClientTestRequest
                {
                    Action = LiveClientTestAction.Enter,
                    OpenId = "ws_open_01",
                    Nickname = "测试观众A"
                }).GetAwaiter().GetResult();
                NetPacket enterReqPkt = peer.ReadPacket();
                Assert.AreEqual(RequestCode.C2SLiveClientTest, enterReqPkt.RequestCode);
                Assert.AreEqual(LiveClientTestAction.Enter, LiveClientTestRequest.Parser.ParseFrom(enterReqPkt.Body).Action);

                var enterPush = new LivePlayerEnterNotify
                {
                    RoomId = "room",
                    FirstEnter = true,
                    Player = new PlayerSnapshot { PlayerId = 10086, Nickname = "测试观众A" },
                    Modules = new PlayerModulesData
                    {
                        Troop = new TroopModuleData { SchemaVersion = 1 }
                    }
                };
                enterPush.Modules.Troop.Troops.Add(new TroopData { TroopId = 10001, Level = 2 });
                peer.SendPacket(RequestCode.S2CPlayerEnter, enterPush);
                peer.SendPacket(RequestCode.S2CLiveClientTest, new LiveClientTestResponse
                {
                    Accepted = true,
                    Action = LiveClientTestAction.Enter,
                    EventId = "evt_enter_1"
                });

                Assert.IsTrue(SpinWait.SpinUntil(() =>
                {
                    dispatcher.Drain();
                    return entered != null && lastTestAck?.EventId == "evt_enter_1";
                }, 3000));
                Assert.AreEqual(10086UL, entered.Player.PlayerId);
                Assert.AreEqual(1, entered.Modules.Troop.Troops.Count);

                // 2. 模拟玩家选择红方阵营 + S2C_PlayerCampSelected
                client.LiveTest.SendAsync(new LiveClientTestRequest
                {
                    Action = LiveClientTestAction.SelectCamp,
                    OpenId = "ws_open_01",
                    Camp = LivePlayerCamp.Red
                }).GetAwaiter().GetResult();
                Assert.AreEqual(LiveClientTestAction.SelectCamp, LiveClientTestRequest.Parser.ParseFrom(peer.ReadPacket().Body).Action);
                peer.SendPacket(RequestCode.S2CPlayerCampSelected, new LivePlayerCampSelectedNotify
                {
                    RoomId = "room",
                    PlayerId = 10086,
                    Camp = LivePlayerCamp.Red,
                    Changed = true
                });
                Assert.IsTrue(SpinWait.SpinUntil(() =>
                {
                    dispatcher.Drain();
                    return campSelected != null;
                }, 3000));
                Assert.AreEqual(LivePlayerCamp.Red, campSelected.Camp);

                // 3. 模拟玩家送礼 + S2C_PlayerGift（带刷兵数据）
                client.LiveTest.SendAsync(new LiveClientTestRequest
                {
                    Action = LiveClientTestAction.Gift,
                    OpenId = "ws_open_01",
                    GiftId = "112",
                    GiftCount = 3
                }).GetAwaiter().GetResult();
                Assert.AreEqual("112", LiveClientTestRequest.Parser.ParseFrom(peer.ReadPacket().Body).GiftId);
                peer.SendPacket(RequestCode.S2CPlayerGift, new LivePlayerGiftNotify
                {
                    RoomId = "room",
                    PlayerId = 10086,
                    GiftId = "112",
                    GiftCount = 3,
                    GiftValue = 33,
                    EventId = "evt_gift_1",
                    TroopSpawn = new GiftTroopSpawnData { TroopId = 10001, TroopLevel = 2, TroopCount = 3 }
                });
                Assert.IsTrue(SpinWait.SpinUntil(() =>
                {
                    dispatcher.Drain();
                    return gifted != null;
                }, 3000));
                Assert.AreEqual(10001U, gifted.TroopSpawn.TroopId);
                Assert.AreEqual(3U, gifted.TroopSpawn.TroopCount);

                // 4. 服务端广播玩家离开 S2C_PlayerLeave
                peer.SendPacket(RequestCode.S2CPlayerLeave, new LivePlayerLeaveNotify
                {
                    RoomId = "room",
                    PlayerId = 10086,
                    Reason = "leave"
                });
                Assert.IsTrue(SpinWait.SpinUntil(() =>
                {
                    dispatcher.Drain();
                    return left != null;
                }, 3000));
                Assert.AreEqual(10086UL, left.PlayerId);
                client.StopAsync().GetAwaiter().GetResult();
            }
        }

        /// <summary>验证 WebSocket 模式下 EquipmentService 的查询、创建、升级、穿戴、脱下及主动变更通知完整闭环。</summary>
        [Test]
        public void WebSocketSession_EquipmentService_FullGmLifecycle()
        {
            using var wsServer = new LoopbackWebSocketServer();
            var dispatcher = new MainThreadDispatcher();
            using var client = CreateConnectedWsClient(wsServer, dispatcher, out LoopbackWebSocketPeer peer);
            using (peer)
            {
                S2CEquipmentQueryResponse queried = null;
                S2CEquipmentCreateResponse created = null;
                S2CEquipmentUpgradeResponse upgraded = null;
                S2CEquipmentEquipResponse equipped = null;
                S2CEquipmentUnequipResponse unequipped = null;
                S2CEquipmentChangedNotify changed = null;

                client.Equipment.QueryResponseReceived += r => queried = r;
                client.Equipment.CreateResponseReceived += r => created = r;
                client.Equipment.UpgradeResponseReceived += r => upgraded = r;
                client.Equipment.EquipResponseReceived += r => equipped = r;
                client.Equipment.UnequipResponseReceived += r => unequipped = r;
                client.Equipment.Changed += n => changed = n;

                const ulong playerId = 77UL;
                const ulong equipUid = 9001UL;

                client.Equipment.QueryAsync(playerId).GetAwaiter().GetResult();
                Assert.AreEqual(RequestCode.C2SEquipmentQuery, peer.ReadPacket().RequestCode);
                peer.SendPacket(RequestCode.S2CEquipmentQuery, new S2CEquipmentQueryResponse
                {
                    Accepted = true,
                    PlayerId = playerId,
                    ModuleVersion = 1,
                    Module = new EquipmentModuleData { SchemaVersion = 1 }
                });

                client.Equipment.CreateAsync("op-create", playerId, 334).GetAwaiter().GetResult();
                Assert.AreEqual(334U, C2SEquipmentCreateRequest.Parser.ParseFrom(peer.ReadPacket().Body).EquipmentId);
                var item = new EquipmentData { EquipmentUid = equipUid, EquipmentId = 334, Level = 1, Quality = EquipmentQuality.Rare };
                peer.SendPacket(RequestCode.S2CEquipmentCreate, new S2CEquipmentCreateResponse
                {
                    Accepted = true,
                    OperationId = "op-create",
                    PlayerId = playerId,
                    ModuleVersion = 2,
                    Equipment = item
                });
                peer.SendPacket(RequestCode.S2CEquipmentChanged, new S2CEquipmentChangedNotify
                {
                    PlayerId = playerId,
                    ModuleVersion = 2,
                    ChangeType = EquipmentChangeType.Created,
                    Equipment = item,
                    OperationId = "op-create"
                });

                client.Equipment.UpgradeAsync("op-upg", playerId, equipUid).GetAwaiter().GetResult();
                Assert.AreEqual(equipUid, C2SEquipmentUpgradeRequest.Parser.ParseFrom(peer.ReadPacket().Body).EquipmentUid);
                var upgradedItem = item.Clone();
                upgradedItem.Level = 2;
                peer.SendPacket(RequestCode.S2CEquipmentUpgrade, new S2CEquipmentUpgradeResponse
                {
                    Accepted = true,
                    OperationId = "op-upg",
                    PlayerId = playerId,
                    ModuleVersion = 3,
                    Equipment = upgradedItem
                });

                client.Equipment.EquipAsync("op-eq", playerId, equipUid, 1).GetAwaiter().GetResult();
                Assert.AreEqual(1U, C2SEquipmentEquipRequest.Parser.ParseFrom(peer.ReadPacket().Body).TargetSlot);
                var equippedItem = upgradedItem.Clone();
                equippedItem.EquippedSlot = 1;
                peer.SendPacket(RequestCode.S2CEquipmentEquip, new S2CEquipmentEquipResponse
                {
                    Accepted = true,
                    OperationId = "op-eq",
                    PlayerId = playerId,
                    ModuleVersion = 4,
                    Equipment = equippedItem
                });

                client.Equipment.UnequipAsync("op-uneq", playerId, equipUid).GetAwaiter().GetResult();
                Assert.AreEqual(equipUid, C2SEquipmentUnequipRequest.Parser.ParseFrom(peer.ReadPacket().Body).EquipmentUid);
                var unequippedItem = equippedItem.Clone();
                unequippedItem.EquippedSlot = 0;
                peer.SendPacket(RequestCode.S2CEquipmentUnequip, new S2CEquipmentUnequipResponse
                {
                    Accepted = true,
                    OperationId = "op-uneq",
                    PlayerId = playerId,
                    ModuleVersion = 5,
                    Equipment = unequippedItem
                });

                Assert.IsTrue(SpinWait.SpinUntil(() =>
                {
                    dispatcher.Drain();
                    return queried != null && created != null && changed != null &&
                           upgraded != null && equipped != null && unequipped != null;
                }, 3000));

                Assert.AreEqual(2U, upgraded.Equipment.Level);
                Assert.AreEqual(1U, equipped.Equipment.EquippedSlot);
                Assert.AreEqual(0U, unequipped.Equipment.EquippedSlot);
                Assert.AreEqual(EquipmentChangeType.Created, changed.ChangeType);
                client.StopAsync().GetAwaiter().GetResult();
            }
        }

        /// <summary>验证 WebSocket 模式下 PK 匹配/取消、直连开局、礼物刷兵与分阵营贡献榜、主播技能幂等确认、断流重连权威快照恢复及自然结算。</summary>
        [Test]
        public void WebSocketSession_PkService_FullBattleAndReconnectLifecycle()
        {
            using var wsServer = new LoopbackWebSocketServer();
            var dispatcher = new MainThreadDispatcher();
            using var client = CreateConnectedWsClient(wsServer, dispatcher, out LoopbackWebSocketPeer peer);

            SessionSnapshot startedSnapshot = null;
            SessionSnapshot refreshedSnapshot = null;
            var commandAcks = new List<PKCommandAck>();
            var syncCommands = new List<SyncCommand>();

            client.Pk.BattleStarted += s => startedSnapshot = s;
            client.Pk.BattleSnapshotRefreshed += s => refreshedSnapshot = s;
            client.Pk.CommandAcknowledged += ack => commandAcks.Add(ack);
            client.Pk.SyncCommandReceived += cmd => syncCommands.Add(cmd);

            using (peer)
            {
                // 1. 注册随机匹配与取消匹配
                client.Pk.RegisterMatchAsync(180_000).GetAwaiter().GetResult();
                NetPacket matchPkt = peer.ReadPacket();
                Assert.AreEqual(RequestCode.C2SPkSession, matchPkt.RequestCode);
                Assert.AreEqual(ActionCode.Match, matchPkt.ActionCode);
                peer.SendPacket(RequestCode.S2CPkStart, new PKStartClientResponse { Accepted = true, Reason = "match_queued" });
                Assert.IsTrue(SpinWait.SpinUntil(() => client.Pk.WaitingForMatch, 3000));

                client.Pk.CancelMatchAsync("user_cancel").GetAwaiter().GetResult();
                NetPacket cancelPkt = peer.ReadPacket();
                Assert.AreEqual(ActionCode.Four, cancelPkt.ActionCode);
                peer.SendPacket(RequestCode.S2CPkStart, new PKStartClientResponse { Accepted = true, Reason = "user_cancel" });
                Assert.IsTrue(SpinWait.SpinUntil(() => !client.Pk.WaitingForMatch, 3000));

                // 2. 指定对手直播间直连开局
                client.Pk.StartDirectAsync("room_rival", 60_000, "pk_ws_01").GetAwaiter().GetResult();
                NetPacket directPkt = peer.ReadPacket();
                Assert.AreEqual(ActionCode.One, directPkt.ActionCode);
                Assert.AreEqual("room_rival", PKStartClientRequest.Parser.ParseFrom(directPkt.Body).TargetRoomId);

                peer.SendPacket(RequestCode.S2CPkStart, new PKStartClientResponse
                {
                    Accepted = true,
                    Snapshot = new SessionSnapshot
                    {
                        SessionId = "pk_ws_01",
                        Sequence = 1,
                        Status = PKSessionStatus.Running,
                        AnchorA = new PKAnchorInfo { AnchorId = "anchor", RoomId = "room" },
                        AnchorB = new PKAnchorInfo { AnchorId = "rival", RoomId = "room_rival" }
                    }
                });
                Assert.IsTrue(SpinWait.SpinUntil(() =>
                {
                    dispatcher.Drain();
                    return startedSnapshot != null;
                }, 3000));
                Assert.AreEqual("pk_ws_01", client.Pk.CurrentSession.SessionId);

                // 3. PK 礼物同步（含双方贡献榜与刷兵）+ 主播技能释放与重复幂等回执
                var giftSync = new SyncCommand
                {
                    SessionId = "pk_ws_01",
                    Sequence = 2,
                    Status = PKSessionStatus.Running,
                    ScoreA = 520,
                    ScoreB = 100,
                    Gift = new GiftSyncPayload { PlayerId = 10086, GiftId = "112", AddScore = 520, ScoreA = 520, ScoreB = 100 }
                };
                giftSync.Gift.FightRank.Add(new PlayerScoreRankEntry { Side = PKSide.A, Rank = 1, PlayerId = 10086, Score = 520 });
                giftSync.Gift.FightRank.Add(new PlayerScoreRankEntry { Side = PKSide.B, Rank = 1, PlayerId = 20086, Score = 100 });
                giftSync.Gift.TroopSpawns.Add(new GiftTroopSpawnData { TroopId = 10001, TroopLevel = 2, TroopCount = 5 });
                peer.SendPacket(RequestCode.S2CPkSync, giftSync);

                client.Pk.SendSkillAsync(1, "skill_evt_01", "pk_ws_01").GetAwaiter().GetResult();
                RoleFightEvent skillReq = RoleFightEvent.Parser.ParseFrom(peer.ReadPacket().Body);
                Assert.AreEqual("pk_ws_01", skillReq.ExpectedSessionId);
                Assert.AreEqual("skill_evt_01", skillReq.EventId);

                peer.SendPacket(RequestCode.S2CPkCommandAck, new PKCommandAck
                {
                    Accepted = true,
                    Duplicate = false,
                    SessionId = "pk_ws_01",
                    EventId = "skill_evt_01"
                });
                peer.SendPacket(RequestCode.S2CPkCommandAck, new PKCommandAck
                {
                    Accepted = true,
                    Duplicate = true,
                    SessionId = "pk_ws_01",
                    EventId = "skill_evt_01"
                });

                Assert.IsTrue(SpinWait.SpinUntil(() =>
                {
                    dispatcher.Drain();
                    return commandAcks.Count == 2 && syncCommands.Count == 1;
                }, 3000));
                Assert.AreEqual(520L, client.Pk.GetFightRank(PKSide.A)[0].Score);
                Assert.AreEqual(100L, client.Pk.GetFightRank(PKSide.B)[0].Score);
                Assert.IsFalse(commandAcks[0].Duplicate);
                Assert.IsTrue(commandAcks[1].Duplicate);
            }

            // 4. 模拟 PK 中途 WebSocket 断流并在宽限期内重连恢复权威快照（含 Boss 与阵营 Buff）
            Assert.IsTrue(SpinWait.SpinUntil(() => client.State == TransportState.Disconnected, 3000));
            using (LoopbackWebSocketPeer recoveredPeer = BeginWsLogin(wsServer, client, string.Empty, out Task<AnchorSessionStartResult> rebindTask))
            {
                AcceptWsLogin(recoveredPeer, rebindTask);
                var recoverySnap = new SessionSnapshot
                {
                    SessionId = "pk_ws_01",
                    Sequence = 5,
                    Status = PKSessionStatus.Running,
                    ScoreA = 880,
                    ScoreB = 300,
                    BossSpawned = true,
                    BossId = "boss_dragon",
                    BossMaxHp = 10000,
                    BossHp = 6500
                };
                recoverySnap.ActiveBuffs.Add(new CampBuffState
                {
                    InstanceId = "buff_1",
                    BuffId = 101,
                    TargetSide = PKSide.A,
                    StackCount = 1
                });
                recoveredPeer.SendPacket(RequestCode.S2CPkStart, new PKStartClientResponse
                {
                    Accepted = true,
                    Reason = "reconnect_recovered",
                    Snapshot = recoverySnap
                });

                Assert.IsTrue(SpinWait.SpinUntil(() =>
                {
                    dispatcher.Drain();
                    return refreshedSnapshot != null;
                }, 3000));
                SessionSnapshot current = client.Pk.GetCurrentSession(out bool isRefresh);
                Assert.IsTrue(isRefresh);
                Assert.AreEqual(880L, current.ScoreA);
                Assert.IsTrue(current.BossSpawned);
                Assert.AreEqual(1, current.ActiveBuffs.Count);

                // 5. 对局自然结束结算
                recoveredPeer.SendPacket(RequestCode.S2CPkSync, new SyncCommand
                {
                    SessionId = "pk_ws_01",
                    Sequence = 6,
                    Status = PKSessionStatus.Ended,
                    ScoreA = 880,
                    ScoreB = 300,
                    End = new EndSyncPayload { WinnerSide = PKSide.A, ScoreA = 880, ScoreB = 300, Reason = "timeout" }
                });
                Assert.IsTrue(SpinWait.SpinUntil(() =>
                {
                    dispatcher.Drain();
                    return client.Pk.CurrentSession == null;
                }, 3000));
                client.StopAsync().GetAwaiter().GetResult();
            }
        }

        /// <summary>验证同一 NetworkClient 在运行期从默认 WSS 热切换至 TCP 再切回 WSS 时，所有服务收发与回调均保持正常。</summary>
        [Test]
        public void DualStack_HotSwitch_WebSocket_To_Tcp_And_Back_PreservesCallbacks()
        {
            using var wsServer = new LoopbackWebSocketServer();
            var tcpListener = new TcpListener(IPAddress.Loopback, 0);
            tcpListener.Start();
            try
            {
                var config = new NetworkConfig
                {
                    TransportMode = NetworkTransportMode.WebSocket,
                    WebSocketUrl = wsServer.Uri.ToString(),
                    Host = "127.0.0.1",
                    Port = ((IPEndPoint)tcpListener.LocalEndpoint).Port,
                    RequestTimeoutSeconds = 3f,
                    HeartbeatIntervalSeconds = 60f
                };
                var dispatcher = new MainThreadDispatcher();
                using var client = new NetworkClient(config, dispatcher);

                var beats = new List<string>();
                client.Heartbeat.HeartbeatReceived += b => beats.Add(b.Tag);

                // 阶段 1：默认 WebSocket 连接并收发心跳
                using (LoopbackWebSocketPeer wsPeer1 = BeginWsLogin(wsServer, client, string.Empty, out Task<AnchorSessionStartResult> wsStart1))
                {
                    AcceptWsLogin(wsPeer1, wsStart1);
                    Assert.AreEqual(NetworkTransportMode.WebSocket, client.ActiveTransportMode);
                    client.Heartbeat.SendOnceAsync().GetAwaiter().GetResult();
                    Assert.AreEqual(RequestCode.Beat, wsPeer1.ReadPacket().RequestCode);
                    wsPeer1.SendPacket(RequestCode.Beat, new ClientHeartbeat { Tag = "from-ws-1", ServerTimeMs = 1 });
                    Assert.IsTrue(SpinWait.SpinUntil(() => { dispatcher.Drain(); return beats.Count == 1; }, 3000));
                }

                // 阶段 2：运行期热切换至原生 TCP 并收发心跳
                var bindOpts = new BindOptions { AnchorId = "anchor", RoomId = "room" };
                Task<AnchorSessionStartResult> tcpSwitchTask = client.SwitchTransportAndBindAsync(NetworkTransportMode.Tcp, bindOpts);
                Task<TcpClient> tcpAccept = tcpListener.AcceptTcpClientAsync();
                Assert.IsTrue(tcpAccept.Wait(3000));
                using (TcpClient tcpPeer = tcpAccept.Result)
                {
                    tcpPeer.ReceiveTimeout = 3000;
                    NetPacket tcpBindReq = ReadTcpPacket(tcpPeer);
                    Assert.AreEqual(RequestCode.Bind, tcpBindReq.RequestCode);
                    SendTcpPacket(tcpPeer, RequestCode.Bind, new ClientBindResponse { Accepted = true, AnchorId = "anchor", RoomId = "room" });
                    Assert.IsTrue(tcpSwitchTask.GetAwaiter().GetResult().Success);
                    Assert.AreEqual(NetworkTransportMode.Tcp, client.ActiveTransportMode);

                    client.Heartbeat.SendOnceAsync().GetAwaiter().GetResult();
                    Assert.AreEqual(RequestCode.Beat, ReadTcpPacket(tcpPeer).RequestCode);
                    SendTcpPacket(tcpPeer, RequestCode.Beat, new ClientHeartbeat { Tag = "from-tcp", ServerTimeMs = 2 });
                    Assert.IsTrue(SpinWait.SpinUntil(() => { dispatcher.Drain(); return beats.Count == 2; }, 3000));
                }

                // 阶段 3：运行期再热切回 WebSocket 并收发心跳
                Task<AnchorSessionStartResult> wsSwitchBackTask = client.SwitchTransportAndBindAsync(NetworkTransportMode.WebSocket, bindOpts);
                using (LoopbackWebSocketPeer wsPeer2 = wsServer.AcceptPeer())
                {
                    Assert.AreEqual(RequestCode.Bind, wsPeer2.ReadPacket().RequestCode);
                    wsPeer2.SendPacket(RequestCode.Bind, new ClientBindResponse { Accepted = true, AnchorId = "anchor", RoomId = "room" });
                    Assert.IsTrue(wsSwitchBackTask.GetAwaiter().GetResult().Success);
                    Assert.AreEqual(NetworkTransportMode.WebSocket, client.ActiveTransportMode);

                    client.Heartbeat.SendOnceAsync().GetAwaiter().GetResult();
                    Assert.AreEqual(RequestCode.Beat, wsPeer2.ReadPacket().RequestCode);
                    wsPeer2.SendPacket(RequestCode.Beat, new ClientHeartbeat { Tag = "from-ws-2", ServerTimeMs = 3 });
                    Assert.IsTrue(SpinWait.SpinUntil(() => { dispatcher.Drain(); return beats.Count == 3; }, 3000));
                }

                CollectionAssert.AreEqual(new[] { "from-ws-1", "from-tcp", "from-ws-2" }, beats);
                client.StopAsync().GetAwaiter().GetResult();
            }
            finally
            {
                tcpListener.Stop();
            }
        }

        /// <summary>创建并完成一次标准的本地 WebSocket 客户端连接与主播绑定。</summary>
        private static NetworkClient CreateConnectedWsClient(
            LoopbackWebSocketServer wsServer,
            MainThreadDispatcher dispatcher,
            out LoopbackWebSocketPeer peer)
        {
            var config = new NetworkConfig
            {
                TransportMode = NetworkTransportMode.WebSocket,
                WebSocketUrl = wsServer.Uri.ToString(),
                RequestTimeoutSeconds = 3f,
                HeartbeatIntervalSeconds = 60f
            };
            var client = new NetworkClient(config, dispatcher);
            peer = BeginWsLogin(wsServer, client, string.Empty, out Task<AnchorSessionStartResult> startTask);
            AcceptWsLogin(peer, startTask);
            return client;
        }

        /// <summary>发起异步 WebSocket 登录并在测试服务端接收校验首条 Bind 请求帧。</summary>
        private static LoopbackWebSocketPeer BeginWsLogin(
            LoopbackWebSocketServer wsServer,
            NetworkClient client,
            string authTicket,
            out Task<AnchorSessionStartResult> startTask)
        {
            var bind = new BindOptions
            {
                AnchorId = "anchor",
                AnchorName = "测试主播",
                RoomId = "room",
                AuthTicket = authTicket
            };
            startTask = client.ConnectAndBindAsync(bind);
            LoopbackWebSocketPeer peer = wsServer.AcceptPeer();
            NetPacket packet = peer.ReadPacket();
            Assert.AreEqual(RequestCode.Bind, packet.RequestCode);
            Assert.AreEqual(authTicket ?? string.Empty, ClientBindRequest.Parser.ParseFrom(packet.Body).AuthTicket);
            return peer;
        }

        /// <summary>从测试服务端回写接受绑定的响应并断言客户端登录完成。</summary>
        private static void AcceptWsLogin(LoopbackWebSocketPeer peer, Task<AnchorSessionStartResult> startTask)
        {
            peer.SendPacket(RequestCode.Bind, new ClientBindResponse
            {
                Accepted = true,
                AnchorId = "anchor",
                RoomId = "room"
            });
            Assert.IsTrue(startTask.GetAwaiter().GetResult().Success);
        }

        /// <summary>从原生 TCP 对端流读取一条完整协议帧。</summary>
        private static NetPacket ReadTcpPacket(TcpClient peer)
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

        /// <summary>向原生 TCP 对端流写入一条编码后的协议帧。</summary>
        private static void SendTcpPacket(TcpClient peer, RequestCode route, IMessage message)
        {
            byte[] frame = PacketCodec.Encode(route, ActionCode.None, 1, message.ToByteArray());
            peer.GetStream().Write(frame, 0, frame.Length);
        }
    }

    /// <summary>
    /// 基于标准 TcpListener 实现的零依赖本地回环 RFC 6455 WebSocket 测试服务端。
    /// 用于在 Unity EditMode 与纯 .NET 环境下对 WebSocketTransport 执行真实握手与二进制帧收发测试。
    /// </summary>
    internal sealed class LoopbackWebSocketServer : IDisposable
    {
        private readonly TcpListener _listener;

        /// <summary>在本地回环随机空闲端口启动 WebSocket 监听。</summary>
        public LoopbackWebSocketServer()
        {
            _listener = new TcpListener(IPAddress.Loopback, 0);
            _listener.Start();
            int port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            Uri = new Uri($"ws://127.0.0.1:{port}/ws");
        }

        public Uri Uri { get; }

        /// <summary>接受一个客户端连接并完成 HTTP 101 WebSocket 升级握手。</summary>
        public LoopbackWebSocketPeer AcceptPeer(int timeoutMs = 3000)
        {
            Task<TcpClient> acceptTask = _listener.AcceptTcpClientAsync();
            Assert.IsTrue(acceptTask.Wait(timeoutMs), "Timed out waiting for WebSocket client connection.");
            TcpClient tcp = acceptTask.Result;
            tcp.NoDelay = true;
            tcp.ReceiveTimeout = timeoutMs;
            tcp.SendTimeout = timeoutMs;
            CompleteServerHandshake(tcp.GetStream());
            return new LoopbackWebSocketPeer(tcp);
        }

        /// <summary>解析客户端 HTTP Upgrade 请求头并回写符合 RFC 6455 规范的 Sec-WebSocket-Accept 响应。</summary>
        private static void CompleteServerHandshake(NetworkStream stream)
        {
            var headerBytes = new List<byte>(512);
            var single = new byte[1];
            while (true)
            {
                int read = stream.Read(single, 0, 1);
                if (read <= 0)
                    throw new EndOfStreamException("Unexpected EOF during WebSocket HTTP handshake.");
                headerBytes.Add(single[0]);
                int n = headerBytes.Count;
                if (n >= 4 &&
                    headerBytes[n - 4] == '\r' &&
                    headerBytes[n - 3] == '\n' &&
                    headerBytes[n - 2] == '\r' &&
                    headerBytes[n - 1] == '\n')
                {
                    break;
                }
            }

            string requestText = Encoding.ASCII.GetString(headerBytes.ToArray());
            string wsKey = null;
            foreach (string line in requestText.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.StartsWith("Sec-WebSocket-Key:", StringComparison.OrdinalIgnoreCase))
                {
                    wsKey = line.Substring("Sec-WebSocket-Key:".Length).Trim();
                    break;
                }
            }

            if (string.IsNullOrEmpty(wsKey))
                throw new InvalidDataException("Missing Sec-WebSocket-Key in handshake request.");

            string acceptKey;
            using (SHA1 sha1 = SHA1.Create())
            {
                byte[] hash = sha1.ComputeHash(Encoding.ASCII.GetBytes(wsKey + "258EAFA5-E914-47DA-95CA-C5AB0DC85B11"));
                acceptKey = Convert.ToBase64String(hash);
            }

            string response =
                "HTTP/1.1 101 Switching Protocols\r\n" +
                "Connection: Upgrade\r\n" +
                "Upgrade: websocket\r\n" +
                $"Sec-WebSocket-Accept: {acceptKey}\r\n\r\n";
            byte[] respBytes = Encoding.ASCII.GetBytes(response);
            stream.Write(respBytes, 0, respBytes.Length);
            stream.Flush();
        }

        /// <summary>停止本地回环 WebSocket 监听器。</summary>
        public void Dispose()
        {
            _listener.Stop();
        }
    }

    /// <summary>
    /// 已完成升级握手的本地回环 WebSocket 服务端对端连接，支持收发 RFC 6455 二进制帧与业务协议包。
    /// </summary>
    internal sealed class LoopbackWebSocketPeer : IDisposable
    {
        private readonly TcpClient _tcp;
        private readonly NetworkStream _stream;
        private readonly PacketReader _packetReader = new PacketReader();
        private long _nextServerMsgId;

        /// <summary>封装已完成握手的底层 TCP 连接。</summary>
        public LoopbackWebSocketPeer(TcpClient tcp)
        {
            _tcp = tcp;
            _stream = tcp.GetStream();
        }

        /// <summary>读取并解析客户端通过 WebSocket 发送的下一条完整业务协议包。</summary>
        public NetPacket ReadPacket()
        {
            NetPacket packet;
            while (true)
            {
                PacketReadStatus status = _packetReader.TryRead(out packet);
                if (status == PacketReadStatus.Success)
                    return packet;
                if (status == PacketReadStatus.InvalidPacket)
                    throw new InvalidDataException("Invalid packet header received from client.");

                byte[] payload = ReadNextBinaryFramePayload();
                _packetReader.Append(payload, 0, payload.Length);
            }
        }

        /// <summary>将业务 Protobuf 消息编码为 20 字节头二进制帧并通过 WebSocket Binary 帧发送给客户端。</summary>
        public void SendPacket(RequestCode requestCode, IMessage message, ActionCode actionCode = ActionCode.None)
        {
            long msgId = Interlocked.Increment(ref _nextServerMsgId);
            byte[] packetBytes = PacketCodec.Encode(requestCode, actionCode, msgId, message.ToByteArray());
            SendRawBinaryFrame(packetBytes);
        }

        /// <summary>向客户端发送原始未掩码的 RFC 6455 Binary WebSocket 数据帧。</summary>
        public void SendRawBinaryFrame(byte[] payload)
        {
            using var ms = new MemoryStream();
            ms.WriteByte(0x82); // FIN=1, Opcode=2 (Binary)
            if (payload.Length <= 125)
            {
                ms.WriteByte((byte)payload.Length);
            }
            else if (payload.Length <= ushort.MaxValue)
            {
                ms.WriteByte(126);
                ms.WriteByte((byte)((payload.Length >> 8) & 0xFF));
                ms.WriteByte((byte)(payload.Length & 0xFF));
            }
            else
            {
                ms.WriteByte(127);
                ulong len = (ulong)payload.Length;
                for (int i = 7; i >= 0; i--)
                    ms.WriteByte((byte)((len >> (i * 8)) & 0xFF));
            }

            ms.Write(payload, 0, payload.Length);
            byte[] wire = ms.ToArray();
            _stream.Write(wire, 0, wire.Length);
            _stream.Flush();
        }

        /// <summary>从客户端流读取下一帧二进制负载（自动跳过 Ping 控制帧并解开客户端掩码）。</summary>
        private byte[] ReadNextBinaryFramePayload()
        {
            while (true)
            {
                byte[] head = ReadExact(2);
                int opcode = head[0] & 0x0F;
                bool masked = (head[1] & 0x80) != 0;
                long len = head[1] & 0x7F;
                if (len == 126)
                {
                    byte[] ext = ReadExact(2);
                    len = (ext[0] << 8) | ext[1];
                }
                else if (len == 127)
                {
                    byte[] ext = ReadExact(8);
                    len = 0;
                    for (int i = 0; i < 8; i++)
                        len = (len << 8) | ext[i];
                }

                byte[] maskKey = masked ? ReadExact(4) : null;
                byte[] payload = len > 0 ? ReadExact((int)len) : Array.Empty<byte>();
                if (masked)
                {
                    for (int i = 0; i < payload.Length; i++)
                        payload[i] ^= maskKey[i & 3];
                }

                if (opcode == 0x8) // Close
                    throw new EndOfStreamException("Client sent WebSocket Close frame.");
                if (opcode == 0x9) // Ping -> Pong
                {
                    SendPong(payload);
                    continue;
                }
                if (opcode == 0xA) // Pong
                    continue;

                return payload;
            }
        }

        /// <summary>响应客户端 WebSocket Ping 控制帧。</summary>
        private void SendPong(byte[] payload)
        {
            byte[] pong = new byte[2 + payload.Length];
            pong[0] = 0x8A;
            pong[1] = (byte)payload.Length;
            Buffer.BlockCopy(payload, 0, pong, 2, payload.Length);
            _stream.Write(pong, 0, pong.Length);
            _stream.Flush();
        }

        /// <summary>从底层流精确读取指定字节数。</summary>
        private byte[] ReadExact(int count)
        {
            byte[] buf = new byte[count];
            int offset = 0;
            while (offset < count)
            {
                int n = _stream.Read(buf, offset, count - offset);
                if (n <= 0)
                    throw new EndOfStreamException("Unexpected EOF while reading WebSocket frame.");
                offset += n;
            }
            return buf;
        }

        /// <summary>发送正常关闭帧并销毁对端连接。</summary>
        public void Dispose()
        {
            try
            {
                byte[] closeFrame = { 0x88, 0x00 };
                _stream.Write(closeFrame, 0, closeFrame.Length);
                _stream.Flush();
            }
            catch
            {
            }

            try
            {
                _tcp.Close();
            }
            catch
            {
            }

            _tcp.Dispose();
        }
    }
}
