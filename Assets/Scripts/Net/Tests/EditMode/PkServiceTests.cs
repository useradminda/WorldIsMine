using ClientProtocol;
using Google.Protobuf;
using NUnit.Framework;
using PlayerProtocol;
using WorldIsMine.Net.Protocol;
using WorldIsMine.Net.Runtime;
using WorldIsMine.Net.Services;
using WorldIsMine.Net.Transport;

namespace WorldIsMine.Net.Tests
{
    public sealed class PkServiceTests
    {
        [Test]
        public void FightRank_SeparatesBothSidesAndIgnoresStaleOrOmittedGiftRanks()
        {
            using var transport = new TcpTransport();
            var router = new MessageRouter();
            var mainThread = new MainThreadDispatcher();
            var service = new PkService(transport, router, mainThread);
            var a = new PlayerScoreRankEntry { Side = PKSide.A, Rank = 1, PlayerId = 42, Score = 1000 };
            var b = new PlayerScoreRankEntry { Side = PKSide.B, Rank = 1, PlayerId = 42, Score = 50000 };

            void Snapshot(long sequence, params PlayerScoreRankEntry[] entries)
            {
                var snapshot = new SessionSnapshot
                {
                    SessionId = "pk", Sequence = sequence, Status = PKSessionStatus.Running
                };
                snapshot.FightRank.Add(entries);
                var response = new PKStartClientResponse { Accepted = true, Snapshot = snapshot };
                Assert.IsTrue(router.Dispatch(new NetPacket(RequestCode.S2CPkStart, ActionCode.None,
                    sequence, response.ToByteArray())));
            }

            void Gift(string session, long sequence, params PlayerScoreRankEntry[] entries)
            {
                var command = new SyncCommand
                {
                    SessionId = session, Sequence = sequence, Status = PKSessionStatus.Running,
                    Gift = new GiftSyncPayload { PlayerId = 42 }
                };
                command.Gift.FightRank.Add(entries);
                Assert.IsTrue(router.Dispatch(new NetPacket(RequestCode.S2CPkSync, ActionCode.None,
                    sequence, command.ToByteArray())));
            }

            Snapshot(1, a, b);
            Assert.AreEqual(a, service.GetFightRank(PKSide.A)[0]);
            Assert.AreEqual(b, service.GetFightRank(PKSide.B)[0]);

            var firstA = new PlayerScoreRankEntry { Side = PKSide.A, Rank = 1, PlayerId = 43, Score = 30000 };
            a.Rank = 2;
            Gift("pk", 3, firstA, a, b);
            Gift("pk", 4); // 已被较新榜单覆盖的礼物补发。
            Gift("pk", 2, a);
            Gift("old", 5, a);
            mainThread.Drain();
            var sideA = service.GetFightRank(PKSide.A);
            Assert.AreEqual(2, sideA.Count);
            Assert.AreEqual(firstA, sideA[0]);
            Assert.AreEqual(a, sideA[1]);
            Assert.AreEqual(b, service.GetFightRank(PKSide.B)[0]);
            sideA[0].Score = 0;
            Assert.AreEqual(30000, service.GetFightRank(PKSide.A)[0].Score);

            Snapshot(6);
            Assert.IsEmpty(service.GetFightRank(PKSide.A));
            Assert.IsEmpty(service.GetFightRank(PKSide.B));
        }

        /// <summary>收包线程先缓存恢复快照，重挂读取游标后才派发原出兵。仅首次收到且仍同局的事件补交一次。</summary>
        [TestCase(5, "pk")]
        [TestCase(6, "pk")]
        [TestCase(7, "pk")]
        [TestCase(7, "other")]
        [TestCase(7, "ended")]
        public void QueuedTroops_AfterReattachDeliverOnceOnlyInSameRunningMatch(int sequence, string target)
        {
            using var transport = new TcpTransport();
            var router = new MessageRouter();
            var mainThread = new MainThreadDispatcher();
            var service = new PkService(transport, router, mainThread);
            void Send(RequestCode route, IMessage value) =>
                Assert.IsTrue(router.Dispatch(new NetPacket(route, ActionCode.None, 1, value.ToByteArray())));
            var snapshot = new SessionSnapshot { SessionId = "pk", Status = PKSessionStatus.Running, Sequence = 5 };
            Send(RequestCode.S2CPkStart, new PKStartClientResponse { Accepted = true, Snapshot = snapshot });
            mainThread.Drain();
            var gift = new SyncCommand
            {
                SessionId = "pk", Status = PKSessionStatus.Running, Sequence = 6, EventId = "queued",
                ScoreDelta = 7, ScoreA = 7, Gift = new GiftSyncPayload
                {
                    AddScore = 7, TroopSpawns = { new GiftTroopSpawnData { TroopCount = 2 } },
                    FightRank = { new PlayerScoreRankEntry { Score = 7 } },
                    BuffChanges = { new CampBuffChange { ChangeType = PKCampBuffChangeType.ClearAll } }
                }
            };
            Send(RequestCode.S2CPkSync, gift);
            Send(RequestCode.S2CPkSync, gift);
            if (sequence > 5)
            {
                snapshot.SessionId = target == "other" ? target : "pk";
                snapshot.Sequence = sequence;
                snapshot.ScoreA = 90;
                snapshot.FightRank.Add(new PlayerScoreRankEntry { Score = 90 });
                snapshot.ActiveBuffs.Add(new CampBuffState { TargetSide = PKSide.A });
                Send(RequestCode.S2CPkStart, new PKStartClientResponse { Accepted = true, Snapshot = snapshot });
            }
            if (target == "ended")
                Send(RequestCode.S2CPkEnd, new SubmitGiftResponse { Accepted = true, SessionId = "pk" });

            var restored = service.GetCurrentSession(out _, out _);
            int deliveries = 0;
            service.SyncCommandReceived += command =>
            {
                deliveries++;
                Assert.AreEqual("queued", command.EventId);
                Assert.AreEqual(2, command.Gift.TroopSpawns[0].TroopCount);
                if (command.Sequence > restored.Sequence)
                    Assert.AreEqual(gift, command);
                else
                {
                    Assert.IsTrue(command.DeliveryOnly);
                    Assert.AreEqual(0, command.ScoreDelta);
                    Assert.AreEqual(0, command.Gift.AddScore);
                    Assert.IsEmpty(command.Gift.FightRank);
                    Assert.IsEmpty(command.Gift.BuffChanges);
                }
            };
            mainThread.Drain();
            Assert.AreEqual(target == "pk" ? 1 : 0, deliveries);
            if (sequence > 5) Assert.AreEqual(target == "ended" ? null : snapshot, service.CurrentSession);
            else Assert.AreEqual(6, service.CurrentSession.Sequence);
        }

        /// <summary>主线程处理前断流，已收出兵不能丢失或直接重放。明确无局或已换局则不进入等待。</summary>
        [TestCase(false, "disconnect")]
        [TestCase(true, "disconnect")]
        [TestCase(false, "ended")]
        [TestCase(true, "idle")]
        [TestCase(false, "other")]
        public void QueuedTroops_BeforeRecoveryWaitForTheSameMatch(bool deliveryOnly, string outcome)
        {
            using var transport = new TcpTransport();
            var router = new MessageRouter();
            var mainThread = new MainThreadDispatcher();
            var service = new PkService(transport, router, mainThread);
            void Send(RequestCode route, IMessage value) =>
                Assert.IsTrue(router.Dispatch(new NetPacket(route, ActionCode.None, 1, value.ToByteArray())));
            var snapshot = new SessionSnapshot { SessionId = "pk", Status = PKSessionStatus.Running, Sequence = 5 };
            Send(RequestCode.S2CPkStart, new PKStartClientResponse { Accepted = true, Snapshot = snapshot });
            mainThread.Drain();
            int waiting = 0;
            service.SyncCommandReceived += _ => Assert.Fail("查局前不能直接交给战斗层");
            service.TroopsAwaitingRecovery += command =>
            {
                Assert.IsTrue(command.DeliveryOnly);
                Assert.AreEqual("queued", command.EventId);
                Assert.AreEqual("pk", command.SessionId);
                Assert.AreEqual(2, command.Gift.TroopSpawns[0].TroopCount);
                Assert.AreEqual(0, command.ScoreDelta);
                waiting++;
            };
            Send(RequestCode.S2CPkSync, new SyncCommand
            {
                SessionId = "pk", Status = PKSessionStatus.Running, Sequence = deliveryOnly ? 4 : 6,
                EventId = "queued", DeliveryOnly = deliveryOnly, ScoreDelta = deliveryOnly ? 0 : 7,
                Gift = new GiftSyncPayload { TroopSpawns = { new GiftTroopSpawnData { TroopCount = 2 } } }
            });
            if (outcome == "ended")
                Send(RequestCode.S2CPkEnd, new SubmitGiftResponse { Accepted = true, SessionId = "pk" });
            else if (outcome == "idle")
                Send(RequestCode.S2CPkStart, new PKStartClientResponse { Reason = "room_not_in_pk" });
            else if (outcome == "other")
            {
                snapshot.SessionId = "other";
                Send(RequestCode.S2CPkStart, new PKStartClientResponse { Accepted = true, Snapshot = snapshot });
            }
            else
                typeof(PkService).GetMethod("Reset", System.Reflection.BindingFlags.Instance |
                    System.Reflection.BindingFlags.NonPublic).Invoke(service, null);
            mainThread.Drain();
            Assert.AreEqual(outcome == "disconnect" ? 1 : 0, waiting);
            snapshot.Sequence = 6;
            Send(RequestCode.S2CPkStart, new PKStartClientResponse { Accepted = true, Snapshot = snapshot });
            mainThread.Drain();
            Assert.AreEqual(snapshot, service.CurrentSession);
            Assert.AreEqual(outcome == "disconnect" ? 1 : 0, waiting);
        }

        /// <summary>补交只交给当前运行局的战斗层。即使附带旧状态，也不改计分、榜单、增益、快照和后续序号。</summary>
        [TestCase(6)]
        [TestCase(100)]
        public void DeliveryOnly_LeavesSnapshotAndSequenceUnchanged(int sequence)
        {
            using var transport = new TcpTransport();
            var router = new MessageRouter();
            var mainThread = new MainThreadDispatcher();
            var service = new PkService(transport, router, mainThread);
            var snapshot = new SessionSnapshot
            {
                SessionId = "pk", Status = PKSessionStatus.Running, Sequence = 10, ScoreA = 80, ScoreB = 40,
                FightRank = { new PlayerScoreRankEntry { Side = PKSide.A, Score = 80 } }
            };
            var delivery = new SyncCommand
            {
                SessionId = snapshot.SessionId, Status = PKSessionStatus.Running, DeliveryOnly = true,
                EventId = "offline", Sequence = sequence, ScoreA = 1, ScoreB = 2,
                Gift = new GiftSyncPayload
                {
                    TroopSpawns = { new GiftTroopSpawnData { TroopCount = 1 } },
                    FightRank = { new PlayerScoreRankEntry { Side = PKSide.B, Score = 2 } },
                    BuffChanges = { new CampBuffChange
                    {
                        ChangeType = PKCampBuffChangeType.Applied, Buff = new CampBuffState { TargetSide = PKSide.B }
                    } }
                }
            };
            int deliveries = 0;
            service.SyncCommandReceived += command =>
            {
                Assert.AreEqual(delivery, command);
                deliveries++;
            };
            // 只经协议分发器注入消息，不连接服务器。
            void Send(RequestCode route, IMessage value) =>
                Assert.IsTrue(router.Dispatch(new NetPacket(route, ActionCode.None, 1, value.ToByteArray())));

            Send(RequestCode.S2CPkSync, delivery);
            Send(RequestCode.S2CPkStart, new PKStartClientResponse { Accepted = true, Snapshot = snapshot });
            var other = delivery.Clone();
            other.SessionId = "old";
            Send(RequestCode.S2CPkSync, other);
            Send(RequestCode.S2CPkSync, delivery);
            Assert.AreEqual(0, deliveries);
            Assert.AreEqual(snapshot, service.CurrentSession);
            mainThread.Drain();
            Assert.AreEqual(1, deliveries);
            Assert.AreEqual(snapshot, service.CurrentSession);

            snapshot.Sequence++;
            snapshot.ScoreA++;
            Send(RequestCode.S2CPkStart, new PKStartClientResponse { Accepted = true, Snapshot = snapshot });
            mainThread.Drain();
            Assert.AreEqual(snapshot, service.CurrentSession);
            Send(RequestCode.S2CPkEnd, new SubmitGiftResponse { Accepted = true, SessionId = snapshot.SessionId });
            Send(RequestCode.S2CPkSync, delivery);
            mainThread.Drain();
            Assert.AreEqual(1, deliveries);
            Assert.IsNull(service.CurrentSession);
        }

        [Test]
        public void Reconnect_RefreshesBossAndBuffsWithoutStartingTheSameBattleAgain()
        {
            using var transport = new TcpTransport();
            var router = new MessageRouter();
            var mainThread = new MainThreadDispatcher();
            var service = new PkService(transport, router, mainThread);
            int starts = 0, refreshes = 0;
            SessionSnapshot recovered = null;
            service.BattleStarted += _ => starts++;
            service.BattleSnapshotRefreshed += value => { recovered = value; refreshes++; };
            var snapshot = new SessionSnapshot
            {
                SessionId = "pk", Sequence = 1, Status = PKSessionStatus.Running,
                BossId = "boss", BossMaxHp = 100, BossHp = 100,
                ActiveBuffs = { new CampBuffState { TargetSide = PKSide.A, BuffId = 7 } }
            };
            void Receive(string reason)
            {
                var response = new PKStartClientResponse { Accepted = true, Reason = reason, Snapshot = snapshot };
                Assert.IsTrue(router.Dispatch(new NetPacket(RequestCode.S2CPkStart, ActionCode.None,
                    snapshot.Sequence, response.ToByteArray())));
            }

            Receive("match_success");
            mainThread.Drain();
            Assert.IsFalse(service.CurrentSession.BossSpawned);
            snapshot.Sequence = 3;
            snapshot.BossSpawned = true;
            snapshot.ActiveBuffs.Clear();
            Receive("reconnect_recovered");
            Receive("reconnect_recovered");
            Assert.IsNull(recovered);
            mainThread.Drain();
            Assert.AreEqual(1, starts);
            Assert.AreEqual(1, refreshes);
            Assert.AreEqual(snapshot, recovered);
            Assert.AreEqual(snapshot, service.GetCurrentSession(out bool isRefresh));
            Assert.IsTrue(isRefresh);

            snapshot.BossHp = 42;
            Receive("reconnect_recovered");
            snapshot.Sequence = 2;
            snapshot.BossHp = 100;
            Receive("reconnect_recovered");
            mainThread.Drain();
            Assert.AreEqual(2, refreshes);
            Assert.AreEqual(42, service.CurrentSession.BossHp);
            Assert.AreEqual(42, recovered.BossHp);
            snapshot.SessionId = "new";
            snapshot.Sequence = 0;
            snapshot.BossSpawned = false;
            Receive("match_success");
            mainThread.Drain();
            Assert.AreEqual(2, starts);
            Assert.IsFalse(service.CurrentSession.BossSpawned);
        }

        [Test]
        public void Reconnect_LateSubscriberSeesLatestBossAndBuffsAfterLiveCommands()
        {
            using var transport = new TcpTransport();
            var router = new MessageRouter();
            var mainThread = new MainThreadDispatcher();
            var service = new PkService(transport, router, mainThread);
            int starts = 0;
            service.BattleStarted += _ => starts++;
            var initial = new SessionSnapshot
            {
                SessionId = "pk", Sequence = 1, Status = PKSessionStatus.Running,
                BossId = "boss", BossMaxHp = 100, BossHp = 100
            };
            var response = new PKStartClientResponse
            {
                Accepted = true, Reason = "reconnect_recovered", Snapshot = initial
            };
            router.Dispatch(new NetPacket(RequestCode.S2CPkStart, ActionCode.None, 1, response.ToByteArray()));
            void Send(SyncCommand command)
            {
                command.SessionId = "pk";
                command.Status = PKSessionStatus.Running;
                Assert.IsTrue(router.Dispatch(new NetPacket(RequestCode.S2CPkSync, ActionCode.None,
                    command.Sequence, command.ToByteArray())));
            }

            var buff = new CampBuffState { TargetSide = PKSide.A, BuffId = 7 };
            Send(new SyncCommand
            {
                Sequence = 2, MonsterSpawn = new MonsterSpawnSyncPayload
                { MonsterId = "boss", MonsterMaxHp = 100, MonsterHp = 100 }
            });
            Send(new SyncCommand
            {
                Sequence = 3, Gift = new GiftSyncPayload { BuffChanges =
                { new CampBuffChange { ChangeType = PKCampBuffChangeType.Applied, Buff = buff } } }
            });
            Assert.AreEqual(1, service.CurrentSession.Sequence);
            mainThread.Drain();
            Assert.IsTrue(service.CurrentSession.BossSpawned);
            Assert.AreEqual(buff, service.CurrentSession.ActiveBuffs[0]);
            Send(new SyncCommand
            {
                Sequence = 4, MonsterDamage = new MonsterDamageSyncPayload
                { MonsterId = "boss", MonsterMaxHp = 100, MonsterHp = 0 }
            });
            Send(new SyncCommand
            {
                Sequence = 5, CampBuffChanged = new CampBuffChangedSyncPayload { Changes =
                { new CampBuffChange { ChangeType = PKCampBuffChangeType.Removed, Buff = buff } } }
            });
            router.Dispatch(new NetPacket(RequestCode.S2CPkStart, ActionCode.None, 6, response.ToByteArray()));
            mainThread.Drain();
            var current = service.GetCurrentSession(out bool isRefresh);
            Assert.IsTrue(isRefresh);
            Assert.AreEqual(0, starts);
            Assert.AreEqual(5, current.Sequence);
            Assert.AreEqual(0, current.BossHp);
            Assert.IsEmpty(current.ActiveBuffs);
        }

        /// <summary>适配器重挂时可分辨等待、无局和同局恢复；即使通知在退订期间派发也不依赖回放。</summary>
        [Test]
        public void Reconnect_LateSubscriberDistinguishesUnknownFromConfirmedIdle()
        {
            using var transport = new TcpTransport();
            var router = new MessageRouter();
            var mainThread = new MainThreadDispatcher();
            var service = new PkService(transport, router, mainThread);
            Assert.IsNull(service.GetCurrentSession(out _, out bool idle));
            Assert.IsFalse(idle);
            router.Dispatch(new NetPacket(RequestCode.S2CPkStart, ActionCode.None, 1,
                new PKStartClientResponse { Reason = "server_unavailable" }.ToByteArray()));
            mainThread.Drain();
            Assert.IsNull(service.GetCurrentSession(out _, out idle));
            Assert.IsFalse(idle);
            router.Dispatch(new NetPacket(RequestCode.S2CPkStart, ActionCode.None, 2,
                new PKStartClientResponse { Reason = "room_not_in_pk" }.ToByteArray()));
            mainThread.Drain();
            Assert.IsNull(service.GetCurrentSession(out _, out idle));
            Assert.IsTrue(idle);
            var snapshot = new SessionSnapshot { SessionId = "original", Status = PKSessionStatus.Running };
            router.Dispatch(new NetPacket(RequestCode.S2CPkStart, ActionCode.None, 3,
                new PKStartClientResponse
                {
                    Accepted = true, Reason = "reconnect_recovered", Snapshot = snapshot
                }.ToByteArray()));
            mainThread.Drain();
            Assert.AreEqual(snapshot, service.GetCurrentSession(out bool refresh, out idle));
            Assert.IsTrue(refresh);
            Assert.IsFalse(idle);
            router.Dispatch(new NetPacket(RequestCode.S2CPkEnd, ActionCode.None, 4,
                new SubmitGiftResponse { Accepted = true, SessionId = snapshot.SessionId }.ToByteArray()));
            mainThread.Drain();
            Assert.IsNull(service.GetCurrentSession(out _, out idle));
            Assert.IsTrue(idle);
        }

        [TestCase(false)]
        [TestCase(true)]
        public void LocalGiftKeepsItsRoundBeforeMainThreadDispatch(bool finishBeforeDispatch)
        {
            var router = new MessageRouter();
            var dispatcher = new MainThreadDispatcher();
            var player = new PlayerService(router, dispatcher);
            var rounds = player.LocalRounds;
            Assert.IsTrue(rounds.RequestStart());
            rounds.ConfirmStart(rounds.CurrentId);
            Assert.IsTrue(rounds.TryStart());
            int delivered = 0;
            player.GiftReceived += (_, receipt) =>
            {
                if (rounds.CanDeliver(receipt)) delivered++;
            };
            var gift = new LivePlayerGiftNotify { EventId = "in-battle", LocalRoundId = rounds.CurrentId };
            router.Dispatch(new NetPacket(RequestCode.S2CPlayerGift, ActionCode.None, 1, gift.ToByteArray()));
            if (finishBeforeDispatch) rounds.Finish();
            // 同场重连报告无局。原局已结算时即使重新开了普通局也不能接手旧出兵。
            rounds.SetPk(false);
            if (finishBeforeDispatch)
            {
                Assert.IsTrue(rounds.RequestStart());
                rounds.ConfirmStart(rounds.CurrentId);
                Assert.IsTrue(rounds.TryStart());
            }
            dispatcher.Drain();
            Assert.AreEqual(finishBeforeDispatch ? 0 : 1, delivered);
        }

        [Test]
        public void OnlinePkLossClearsOldRoundAndOnlyAllowsNewLocalGifts()
        {
            using var transport = new TcpTransport();
            var router = new MessageRouter();
            var dispatcher = new MainThreadDispatcher();
            var rounds = new LocalGiftRounds();
            var pk = new PkService(transport, router, dispatcher, rounds);
            Assert.IsTrue(rounds.RequestStart());
            rounds.ConfirmStart(rounds.CurrentId);
            Assert.IsTrue(rounds.TryStart());
            var prior = rounds.Capture(rounds.CurrentId);
            var snapshot = new SessionSnapshot { SessionId = "lost", Status = PKSessionStatus.Running };
            router.Dispatch(new NetPacket(RequestCode.S2CPkStart, ActionCode.None, 1,
                new PKStartClientResponse { Accepted = true, Snapshot = snapshot }.ToByteArray()));
            var during = rounds.Capture(rounds.CurrentId);
            Assert.IsTrue(rounds.AcceptsSdkGift);
            Assert.IsFalse(rounds.RequestStart());
            Assert.IsFalse(rounds.TryStart());
            router.Dispatch(new NetPacket(RequestCode.S2CPkStart, ActionCode.None, 2,
                new PKStartClientResponse { Reason = "server_unavailable" }.ToByteArray()));
            Assert.IsFalse(rounds.RequestStart());
            Assert.IsFalse(rounds.TryStart());
            int clears = 0;
            pk.NoActiveSession += () => clears++;
            router.Dispatch(new NetPacket(RequestCode.S2CPkStart, ActionCode.None, 3,
                new PKStartClientResponse { Reason = "room_not_in_pk" }.ToByteArray()));
            Assert.IsFalse(rounds.AcceptsSdkGift);
            dispatcher.Drain();
            Assert.AreEqual(1, clears);
            Assert.IsNull(pk.CurrentSession);
            Assert.IsTrue(rounds.RequestStart());
            rounds.ConfirmStart(rounds.CurrentId);
            Assert.IsTrue(rounds.TryStart());
            Assert.IsFalse(rounds.CanDeliver(prior));
            Assert.IsFalse(rounds.CanDeliver(during));
            Assert.IsTrue(rounds.CanDeliver(rounds.Capture(rounds.CurrentId)));
        }

        /// <summary>查询失败保留运行状态，明确无局才清除。</summary>
        [Test]
        public void Reconnect_ClearsBattleOnlyWhenServerConfirmsNoActiveSession()
        {
            using var transport = new TcpTransport();
            var router = new MessageRouter();
            var mainThread = new MainThreadDispatcher();
            var service = new PkService(transport, router, mainThread);
            int clears = 0;
            service.NoActiveSession += () => clears++;
            router.Dispatch(new NetPacket(RequestCode.S2CPkStart, ActionCode.None, 1,
                new PKStartClientResponse
                {
                    Accepted = true,
                    Snapshot = new SessionSnapshot { SessionId = "pk", Status = PKSessionStatus.Running }
                }.ToByteArray()));
            router.Dispatch(new NetPacket(RequestCode.S2CPkStart, ActionCode.None, 2,
                new PKStartClientResponse { Reason = "server_unavailable" }.ToByteArray()));
            mainThread.Drain();
            Assert.AreEqual(0, clears);
            Assert.AreEqual("pk", service.CurrentSession.SessionId);

            router.Dispatch(new NetPacket(RequestCode.S2CPkStart, ActionCode.None, 3,
                new PKStartClientResponse { Reason = "room_not_in_pk" }.ToByteArray()));
            Assert.AreEqual(0, clears);
            mainThread.Drain();
            Assert.AreEqual(1, clears);
            Assert.IsNull(service.CurrentSession);
        }

        [Test]
        public void RejectedForfeit_DoesNotNotifyEndOrInterruptGiftUpdates()
        {
            using var transport = new TcpTransport();
            var router = new MessageRouter();
            var mainThread = new MainThreadDispatcher();
            var service = new PkService(transport, router, mainThread);
            int endCount = 0;
            service.BattleEnded += _ => endCount++;
            var snapshot = new SessionSnapshot { SessionId = "pk", Status = PKSessionStatus.Running };
            Assert.IsTrue(router.Dispatch(new NetPacket(RequestCode.S2CPkStart, ActionCode.None, 1,
                new PKStartClientResponse { Accepted = true, Snapshot = snapshot }.ToByteArray())));
            var refusal = new SubmitGiftResponse { Accepted = false, Reason = "voluntary_forfeit_disabled" };
            for (int id = 2; id <= 3; id++)
                Assert.IsTrue(router.Dispatch(new NetPacket(RequestCode.S2CPkEnd, ActionCode.None, id,
                    refusal.ToByteArray())));
            mainThread.Drain();
            Assert.AreEqual(0, endCount);
            Assert.AreEqual(snapshot, service.CurrentSession);

            var rank = new PlayerScoreRankEntry { Side = PKSide.A, PlayerId = 42, Rank = 1, Score = 100 };
            var gift = new SyncCommand
            {
                SessionId = "pk", Sequence = 1, Status = PKSessionStatus.Running,
                CommandKind = PKSyncCommandType.Gift,
                Gift = new GiftSyncPayload { PlayerId = 42, AddScore = 100, FightRank = { rank } }
            };
            Assert.IsTrue(router.Dispatch(new NetPacket(RequestCode.S2CPkSync, ActionCode.None, 4,
                gift.ToByteArray())));
            Assert.AreEqual(rank, service.GetFightRank(PKSide.A)[0]);
        }

        [TestCase("disconnect_forfeit", PKSide.B)]
        [TestCase("duration_end", PKSide.A)]
        [TestCase("both_disconnected", PKSide.A)]
        public void EndSync_UsesServerWinnerAndOriginalScoresWithoutEndResponse(string reason, PKSide winner)
        {
            using var transport = new TcpTransport();
            var router = new MessageRouter();
            var mainThread = new MainThreadDispatcher();
            var service = new PkService(transport, router, mainThread);
            EndSyncPayload received = null;
            service.SyncCommandReceived += command => received = command.End;
            router.Dispatch(new NetPacket(RequestCode.S2CPkStart, ActionCode.None, 1,
                new PKStartClientResponse
                {
                    Accepted = true,
                    Snapshot = new SessionSnapshot { SessionId = "pk", Status = PKSessionStatus.Running }
                }.ToByteArray()));
            var end = new SyncCommand
            {
                SessionId = "pk", Sequence = 2, CommandKind = PKSyncCommandType.End,
                Status = PKSessionStatus.Ended, ScoreA = 10000, ScoreB = 6000, Reason = reason,
                End = new EndSyncPayload
                {
                    WinnerSide = winner, ScoreA = 10000, ScoreB = 6000,
                    Status = PKSessionStatus.Ended, Reason = reason
                }
            };
            Assert.IsTrue(router.Dispatch(new NetPacket(
                RequestCode.S2CPkSync, ActionCode.None, 2, end.ToByteArray())));
            Assert.IsNull(received);
            mainThread.Drain();
            Assert.AreEqual(end.End, received);
            Assert.IsNull(service.CurrentSession);
        }

        // 验证技能确认路由、跨局重试拦截，以及上一局的结束响应不会清掉新局。
        [Test]
        public void SkillAckAndDelayedEndRespectOriginalSession()
        {
            using var transport = new TcpTransport();
            var router = new MessageRouter();
            var mainThread = new MainThreadDispatcher();
            var service = new PkService(transport, router, mainThread);
            PKCommandAck ack = null;
            service.CommandAcknowledged += value => ack = value;
            router.Dispatch(new NetPacket(RequestCode.S2CPkStart, ActionCode.None, 1,
                new PKStartClientResponse { Accepted = true, Snapshot = new SessionSnapshot { SessionId = "new" } }.ToByteArray()));
            router.Dispatch(new NetPacket(RequestCode.S2CPkEnd, ActionCode.None, 2,
                new SubmitGiftResponse { Accepted = true, SessionId = "old" }.ToByteArray()));
            Assert.AreEqual("new", service.CurrentSession.SessionId);
            Assert.Throws<System.InvalidOperationException>(() => { _ = service.SendSkillAsync(1, "skill", "old"); });
            Assert.IsTrue(router.Dispatch(new NetPacket((RequestCode)20006, ActionCode.None, 3,
                new PKCommandAck { EventId = "skill", SessionId = "old", ErrorCode = "session_mismatch" }.ToByteArray())));
            Assert.IsNull(ack);
            mainThread.Drain();
            Assert.AreEqual("session_mismatch", ack.ErrorCode);
            Assert.AreEqual("new", service.CurrentSession.SessionId);
        }

        [Test]
        public void Router_DispatchesPkStartAndRaisesBattleStartedOnMainThread()
        {
            using var transport = new TcpTransport();
            var router = new MessageRouter();
            var mainThread = new MainThreadDispatcher();
            var service = new PkService(transport, router, mainThread);
            SessionSnapshot started = null;
            service.BattleStarted += snapshot => started = snapshot;

            var response = new PKStartClientResponse
            {
                Accepted = true,
                Reason = "match_success",
                Snapshot = new SessionSnapshot
                {
                    SessionId = "pk-session-1",
                    AnchorA = new PKAnchorInfo
                    {
                        AnchorId = "anchor-a",
                        AnchorName = "主播甲",
                        RoomId = "room-a"
                    },
                    AnchorB = new PKAnchorInfo
                    {
                        AnchorId = "anchor-b",
                        AnchorName = "主播乙",
                        RoomId = "room-b"
                    }
                }
            };

            bool handled = router.Dispatch(new NetPacket(
                RequestCode.S2CPkStart,
                ActionCode.None,
                1,
                response.ToByteArray()));

            Assert.IsTrue(handled);
            Assert.IsNull(started);
            Assert.AreEqual(1, mainThread.Drain());
            Assert.AreEqual("pk-session-1", started.SessionId);
            Assert.AreEqual("pk-session-1", service.CurrentSession.SessionId);
            Assert.AreEqual(
                "主播甲  VS  主播乙\n房间A：room-a    房间B：room-b    PK：pk-session-1",
                PkMatchBanner.Format(started));
        }

        [Test]
        public void Router_DispatchesEveryPkServerRoute()
        {
            using var transport = new TcpTransport();
            var router = new MessageRouter();
            var mainThread = new MainThreadDispatcher();
            var service = new PkService(transport, router, mainThread);
            int startCount = 0;
            int endCount = 0;
            int syncCount = 0;
            SyncCommand sync = null;
            service.StartResponseReceived += _ => startCount++;
            service.BattleEnded += _ => endCount++;
            service.SyncCommandReceived += value =>
            {
                syncCount++;
                sync = value;
            };

            Assert.IsTrue(router.Dispatch(new NetPacket(
                RequestCode.S2CPkStart,
                ActionCode.None,
                1,
                new PKStartClientResponse { Accepted = true, Reason = "match_queued" }.ToByteArray())));
            Assert.IsTrue(router.Dispatch(new NetPacket(
                RequestCode.S2CPkEnd,
                ActionCode.None,
                2,
                new SubmitGiftResponse { Accepted = true, SessionId = "pk-session-1" }.ToByteArray())));
            var giftSync = new GiftSyncPayload
            {
                PlayerId = 42,
                GiftId = "13585"
            };
            giftSync.TroopSpawns.Add(new GiftTroopSpawnData
            {
                TroopId = 10001,
                TroopLevel = 3,
                TroopCount = 2
            });
            giftSync.TroopSpawns.Add(new GiftTroopSpawnData
            {
                TroopId = 20001,
                TroopLevel = 2,
                TroopCount = 1
            });
            giftSync.BuffChanges.Add(new CampBuffChange
            {
                ChangeType = PKCampBuffChangeType.Applied,
                Reason = "gift_buff_applied",
                Buff = new CampBuffState
                {
                    InstanceId = "buff:pk-session-1:1:1001",
                    BuffId = 1001,
                    BuffLevel = 1,
                    BuffName = "Battle Will",
                    TargetSide = PKSide.A,
                    StackCount = 1,
                    ExpireTimeMs = 30_000
                }
            });
            Assert.IsTrue(router.Dispatch(new NetPacket(
                RequestCode.S2CPkSync,
                ActionCode.None,
                3,
                new SyncCommand
                {
                    SessionId = "pk-session-1",
                    Sequence = 1,
                    Gift = giftSync
                }.ToByteArray())));

            Assert.AreEqual(3, mainThread.Drain());
            Assert.AreEqual(1, startCount);
            Assert.AreEqual(1, endCount);
            Assert.AreEqual(1, syncCount);
            Assert.AreEqual((ulong)42, sync.Gift.PlayerId);
            Assert.AreEqual(2, sync.Gift.TroopSpawns.Count);
            Assert.AreEqual((uint)3, sync.Gift.TroopSpawns[0].TroopLevel);
            Assert.AreEqual(1, sync.Gift.BuffChanges.Count);
            Assert.AreEqual(PKCampBuffChangeType.Applied, sync.Gift.BuffChanges[0].ChangeType);
        }
    }

    public sealed class PlayerServiceTests
    {
        [Test]
        public void Router_DispatchesPlayerLifecycleAndGiftOnMainThread()
        {
            var router = new MessageRouter();
            var mainThread = new MainThreadDispatcher();
            var service = new PlayerService(router, mainThread);
            LivePlayerEnterNotify entered = null;
            LivePlayerLeaveNotify left = null;
            LivePlayerCampSelectedNotify selected = null;
            LivePlayerGiftNotify gifted = null;
            service.PlayerEntered += value => entered = value;
            service.PlayerLeft += value => left = value;
            service.PlayerCampSelected += value => selected = value;
            service.PlayerGifted += value => gifted = value;

            Assert.IsTrue(router.Dispatch(new NetPacket(
                RequestCode.S2CPlayerEnter,
                ActionCode.None,
                10,
                new LivePlayerEnterNotify
                {
                    RoomId = "room-1",
                    Player = new PlayerSnapshot
                    {
                        PlayerId = 42,
                        Platform = "dy",
                        Nickname = "Alice"
                    },
                    FirstEnter = true,
                    Modules = new PlayerModulesData
                    {
                        Troop = new TroopModuleData
                        {
                            SchemaVersion = 1,
                            Troops =
                            {
                                new TroopData
                                {
                                    TroopId = 10001,
                                    Level = 3,
                                    Exp = 25
                                }
                            }
                        }
                    }
                }.ToByteArray())));
            Assert.IsTrue(router.Dispatch(new NetPacket(
                RequestCode.S2CPlayerGift,
                ActionCode.None,
                13,
                new LivePlayerGiftNotify
                {
                    RoomId = "room-1",
                    PlayerId = 42,
                    GiftId = "13585",
                    GiftCount = 2,
                    GiftValue = 20,
                    EventId = "gift-event-1",
                    TroopSpawn = new GiftTroopSpawnData
                    {
                        TroopId = 10001,
                        TroopLevel = 3,
                        TroopCount = 2
                    }
                }.ToByteArray())));
            Assert.IsTrue(router.Dispatch(new NetPacket(
                RequestCode.S2CPlayerCampSelected,
                ActionCode.None,
                12,
                new LivePlayerCampSelectedNotify
                {
                    RoomId = "room-1",
                    PlayerId = 42,
                    Camp = LivePlayerCamp.Red
                }.ToByteArray())));
            Assert.IsTrue(router.Dispatch(new NetPacket(
                RequestCode.S2CPlayerLeave,
                ActionCode.None,
                11,
                new LivePlayerLeaveNotify
                {
                    RoomId = "room-1",
                    PlayerId = 42,
                    Reason = "viewer_leave"
                }.ToByteArray())));

            Assert.IsNull(entered);
            Assert.IsNull(left);
            Assert.IsNull(selected);
            Assert.IsNull(gifted);
            Assert.AreEqual(4, mainThread.Drain());
            Assert.AreEqual((ulong)42, entered.Player.PlayerId);
            Assert.AreEqual("Alice", entered.Player.Nickname);
            Assert.NotNull(entered.Modules);
            Assert.NotNull(entered.Modules.Troop);
            Assert.AreEqual(1, entered.Modules.Troop.Troops.Count);
            Assert.AreEqual((uint)3, entered.Modules.Troop.Troops[0].Level);
            Assert.AreEqual((ulong)42, left.PlayerId);
            Assert.AreEqual("viewer_leave", left.Reason);
            Assert.AreEqual(LivePlayerCamp.Red, selected.Camp);
            Assert.AreEqual((ulong)42, gifted.PlayerId);
            Assert.AreEqual("13585", gifted.GiftId);
            Assert.NotNull(gifted.TroopSpawn);
            Assert.AreEqual((uint)10001, gifted.TroopSpawn.TroopId);
            Assert.AreEqual((uint)3, gifted.TroopSpawn.TroopLevel);
            Assert.AreEqual(2, gifted.TroopSpawn.TroopCount);
        }

        [Test]
        public void Router_DispatchesLiveTestResponseOnMainThread()
        {
            using var transport = new TcpTransport();
            var router = new MessageRouter();
            var mainThread = new MainThreadDispatcher();
            var service = new LiveTestService(transport, router, mainThread);
            LiveClientTestResponse received = null;
            service.ResponseReceived += value => received = value;

            Assert.IsTrue(router.Dispatch(new NetPacket(
                RequestCode.S2CLiveClientTest,
                ActionCode.None,
                20,
                new LiveClientTestResponse
                {
                    Accepted = true,
                    Action = LiveClientTestAction.Gift,
                    EventId = "event-1"
                }.ToByteArray())));

            Assert.IsNull(received);
            Assert.AreEqual(1, mainThread.Drain());
            Assert.AreEqual(LiveClientTestAction.Gift, received.Action);
            Assert.AreEqual("event-1", received.EventId);
        }
    }

    public sealed class EquipmentServiceTests
    {
        [Test]
        public void Router_DispatchesEveryEquipmentResponseOnMainThread()
        {
            using var transport = new TcpTransport();
            var router = new MessageRouter();
            var mainThread = new MainThreadDispatcher();
            var service = new EquipmentService(transport, router, mainThread);

            S2CEquipmentQueryResponse query = null;
            S2CEquipmentCreateResponse create = null;
            S2CEquipmentUpgradeResponse upgrade = null;
            S2CEquipmentEquipResponse equip = null;
            S2CEquipmentUnequipResponse unequip = null;
            S2CEquipmentChangedNotify changed = null;
            service.QueryResponseReceived += value => query = value;
            service.CreateResponseReceived += value => create = value;
            service.UpgradeResponseReceived += value => upgrade = value;
            service.EquipResponseReceived += value => equip = value;
            service.UnequipResponseReceived += value => unequip = value;
            service.Changed += value => changed = value;

            Assert.IsTrue(router.Dispatch(new NetPacket(
                RequestCode.S2CEquipmentQuery,
                ActionCode.None,
                30,
                new S2CEquipmentQueryResponse
                {
                    Accepted = true,
                    PlayerId = 42,
                    ModuleVersion = 7,
                    Module = new EquipmentModuleData()
                }.ToByteArray())));
            Assert.IsTrue(router.Dispatch(new NetPacket(
                RequestCode.S2CEquipmentCreate,
                ActionCode.None,
                31,
                new S2CEquipmentCreateResponse
                {
                    Accepted = true,
                    PlayerId = 42,
                    Equipment = CreateEquipment(10001, 2001)
                }.ToByteArray())));
            Assert.IsTrue(router.Dispatch(new NetPacket(
                RequestCode.S2CEquipmentUpgrade,
                ActionCode.None,
                32,
                new S2CEquipmentUpgradeResponse
                {
                    Accepted = true,
                    PlayerId = 42,
                    Equipment = CreateEquipment(10001, 2001, 2)
                }.ToByteArray())));
            Assert.IsTrue(router.Dispatch(new NetPacket(
                RequestCode.S2CEquipmentEquip,
                ActionCode.None,
                33,
                new S2CEquipmentEquipResponse
                {
                    Accepted = true,
                    PlayerId = 42,
                    Equipment = CreateEquipment(10001, 2001, 2, 1)
                }.ToByteArray())));
            Assert.IsTrue(router.Dispatch(new NetPacket(
                RequestCode.S2CEquipmentUnequip,
                ActionCode.None,
                34,
                new S2CEquipmentUnequipResponse
                {
                    Accepted = true,
                    PlayerId = 42,
                    Equipment = CreateEquipment(10001, 2001, 2)
                }.ToByteArray())));
            Assert.IsTrue(router.Dispatch(new NetPacket(
                RequestCode.S2CEquipmentChanged,
                ActionCode.None,
                35,
                new S2CEquipmentChangedNotify
                {
                    PlayerId = 42,
                    ChangeType = EquipmentChangeType.Upgraded,
                    Equipment = CreateEquipment(10001, 2001, 3)
                }.ToByteArray())));

            Assert.IsNull(query);
            Assert.IsNull(create);
            Assert.IsNull(upgrade);
            Assert.IsNull(equip);
            Assert.IsNull(unequip);
            Assert.IsNull(changed);
            Assert.AreEqual(6, mainThread.Drain());
            Assert.AreEqual((ulong)42, query.PlayerId);
            Assert.AreEqual((ulong)10001, create.Equipment.EquipmentUid);
            Assert.AreEqual((uint)2, upgrade.Equipment.Level);
            Assert.AreEqual((uint)1, equip.Equipment.EquippedSlot);
            Assert.AreEqual((uint)0, unequip.Equipment.EquippedSlot);
            Assert.AreEqual(EquipmentChangeType.Upgraded, changed.ChangeType);
        }

        private static EquipmentData CreateEquipment(
            ulong equipmentUid,
            uint equipmentId,
            uint level = 1,
            uint equippedSlot = 0)
        {
            return new EquipmentData
            {
                EquipmentUid = equipmentUid,
                EquipmentId = equipmentId,
                Level = level,
                Star = 1,
                Quality = EquipmentQuality.Common,
                EquippedSlot = equippedSlot
            };
        }
    }
}
