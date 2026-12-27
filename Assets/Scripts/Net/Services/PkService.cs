using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using ClientProtocol;
using Google.Protobuf;
using WorldIsMine.Net.Protocol;
using WorldIsMine.Net.Runtime;
using WorldIsMine.Net.Transport;

namespace WorldIsMine.Net.Services
{
    public sealed class PkService
    {
        private const long DefaultDurationMs = 300_000;

        private readonly ITransport _transport;
        private readonly MainThreadDispatcher _mainThread;
        private readonly object _stateGate = new object();

        private string _anchorId = string.Empty;
        private string _roomId = string.Empty;
        private SessionSnapshot _currentSession;
        private bool _snapshotIsRefresh;
        private bool _noActiveSessionConfirmed;
        private long _latestSequence;
        private long _lastFightRankSequence;
        private bool _waitingForMatch;
        private readonly LocalGiftRounds _localRounds;

        public PkService(
            ITransport transport,
            MessageRouter router,
            MainThreadDispatcher mainThread,
            LocalGiftRounds localRounds = null)
        {
            _localRounds = localRounds;
            _transport = transport ?? throw new ArgumentNullException(nameof(transport));
            _mainThread = mainThread ?? throw new ArgumentNullException(nameof(mainThread));
            if (router == null)
                throw new ArgumentNullException(nameof(router));

            router.Register(
                RequestCode.S2CPkStart,
                ActionCode.None,
                PKStartClientResponse.Parser,
                OnStartResponse);
            router.Register(
                RequestCode.S2CPkEnd,
                ActionCode.None,
                SubmitGiftResponse.Parser,
                OnEndResponse);
            router.Register(
                RequestCode.S2CPkCommandAck,
                ActionCode.None,
                PKCommandAck.Parser,
                OnCommandAck);
            router.Register(
                RequestCode.S2CPkSync,
                ActionCode.None,
                SyncCommand.Parser,
                OnSyncCommand);
        }

        public event Action<PKStartClientResponse> StartResponseReceived;
        public event Action<SessionSnapshot> BattleStarted;
        public event Action<SessionSnapshot> BattleSnapshotRefreshed;
        public event Action NoActiveSession;
        public event Action<SubmitGiftResponse> BattleEnded;
        public event Action<SyncCommand> SyncCommandReceived;
        /// <summary>主线程派发前连接已断，等待重绑查局。此事件仅供暂存，不可直接出兵。</summary>
        public event Action<SyncCommand> TroopsAwaitingRecovery;
        public event Action<PKCommandAck> CommandAcknowledged;

        public bool WaitingForMatch
        {
            get
            {
                lock (_stateGate)
                    return _waitingForMatch;
            }
        }

        public SessionSnapshot CurrentSession => GetCurrentSession(out _);

        // 场景晚于网络事件加载时，也要区分开局和恢复，避免重播开局动画。
        public SessionSnapshot GetCurrentSession(out bool isRefresh) => GetCurrentSession(out isRefresh, out _);

        /// <summary>在同一把锁下读取快照和查局结论。断线及新绑定等待查局时，空快照不能证明上一局已结束。</summary>
        public SessionSnapshot GetCurrentSession(out bool isRefresh, out bool noActiveSession)
        {
            lock (_stateGate)
            {
                isRefresh = _currentSession != null && _snapshotIsRefresh;
                noActiveSession = _noActiveSessionConfirmed;
                return _currentSession?.Clone();
            }
        }

        /// <summary>返回指定阵营的贡献榜副本。同一玩家可在双方各占一个名次。</summary>
        public IReadOnlyList<PlayerScoreRankEntry> GetFightRank(PKSide side)
        {
            if (side != PKSide.A && side != PKSide.B)
                throw new ArgumentOutOfRangeException(nameof(side));
            lock (_stateGate)
            {
                if (_currentSession == null)
                    return Array.Empty<PlayerScoreRankEntry>();
                var ranks = new List<PlayerScoreRankEntry>();
                foreach (var entry in _currentSession.FightRank)
                    if (entry.Side == side)
                        ranks.Add(entry.Clone());
                return ranks;
            }
        }

        public Task<long> RegisterMatchAsync(
            long durationMs = DefaultDurationMs,
            CancellationToken cancellationToken = default)
        {
            string roomId = RequireBoundRoom();
            ValidateDuration(durationMs);

            long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var request = new PKMatchmakingRegisterRequest
            {
                RequestId = $"match:{Guid.NewGuid():N}",
                DurationMs = durationMs,
                EnqueueTimeMs = nowMs
            };

            return _transport.SendAsync(
                RequestCode.C2SPkSession,
                ActionCode.Match,
                request.ToByteArray(),
                cancellationToken);
        }

        public Task<long> CancelMatchAsync(
            string reason = "cancelled",
            CancellationToken cancellationToken = default)
        {
            RequireBoundRoom();
            var request = new PKMatchmakingCancelRequest
            {
                Reason = string.IsNullOrWhiteSpace(reason) ? "cancelled" : reason
            };

            return _transport.SendAsync(
                RequestCode.C2SPkSession,
                ActionCode.Four,
                request.ToByteArray(),
                cancellationToken);
        }

        public Task<long> StartDirectAsync(
            string targetRoomId,
            long durationMs = DefaultDurationMs,
            string sessionId = null,
            CancellationToken cancellationToken = default)
        {
            string roomId = RequireBoundRoom();
            if (string.IsNullOrWhiteSpace(targetRoomId))
                throw new ArgumentException("TargetRoomId is required.", nameof(targetRoomId));
            if (string.Equals(roomId, targetRoomId, StringComparison.Ordinal))
                throw new ArgumentException("TargetRoomId must be different from the bound room.", nameof(targetRoomId));
            ValidateDuration(durationMs);

            long nowMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            var request = new PKStartClientRequest
            {
                SessionId = string.IsNullOrWhiteSpace(sessionId)
                    ? $"pk:{Guid.NewGuid():N}"
                    : sessionId,
                TargetRoomId = targetRoomId,
                StartTimeMs = nowMs,
                DurationMs = durationMs
            };

            return _transport.SendAsync(
                RequestCode.C2SPkSession,
                ActionCode.One,
                request.ToByteArray(),
                cancellationToken);
        }

        // 首次发送和重试共用同一局号、事件号。跨局时禁止将旧技能投给新对局。
        public Task<long> SendSkillAsync(int skillId, string eventId, string expectedSessionId,
            CancellationToken cancellationToken = default)
        {
            RoleFightEvent request;
            lock (_stateGate)
            {
                if (string.IsNullOrWhiteSpace(expectedSessionId) || _currentSession?.SessionId != expectedSessionId)
                    throw new InvalidOperationException("技能所属对局已改变。");
                if (string.IsNullOrWhiteSpace(eventId) || eventId.Length > 128 || skillId <= 0)
                    throw new ArgumentException("无效的技能或事件编号。");
                request = new RoleFightEvent
                {
                    ExpectedSessionId = expectedSessionId,
                    EventId = eventId,
                    SkillId = skillId,
                    AnchorId = _anchorId,
                    RoomId = RequireBoundRoom()
                };
            }
            return _transport.SendAsync(RequestCode.C2SRoleFightMsg, ActionCode.One,
                request.ToByteArray(), cancellationToken);
        }

        // 在主线程上通知调用方技能是否被接收，确认消息本身不触发第二次计分。
        private void OnCommandAck(PKCommandAck response, NetPacket packet)
        {
            _mainThread.Post(() => CommandAcknowledged?.Invoke(response));
        }

        internal void SetIdentity(string anchorId, string roomId)
        {
            lock (_stateGate)
            {
                _anchorId = anchorId ?? string.Empty;
                _roomId = roomId ?? string.Empty;
                _currentSession = null;
                _noActiveSessionConfirmed = false;
                _waitingForMatch = false;
            }
        }

        internal void Reset()
        {
            lock (_stateGate)
            {
                _anchorId = string.Empty;
                _roomId = string.Empty;
                _currentSession = null;
                _noActiveSessionConfirmed = false;
                _waitingForMatch = false;
            }
        }

        private void OnStartResponse(PKStartClientResponse response, NetPacket packet)
        {
            SessionSnapshot snapshot = null;
            bool refresh = false;
            bool noActiveSession = !response.Accepted && response.Reason == "room_not_in_pk";
            lock (_stateGate)
            {
                if (response.Accepted && response.Snapshot != null)
                {
                    _noActiveSessionConfirmed = false;
                    _waitingForMatch = false;
                    bool sameSession = _currentSession?.SessionId == response.Snapshot.SessionId;
                    // 相同序号也可能带来状态修正，只忽略落后或内容完全相同的快照。
                    if (!sameSession || (response.Snapshot.Sequence >= _latestSequence &&
                                         !_currentSession.Equals(response.Snapshot)))
                    {
                        refresh = sameSession || response.Reason == "reconnect_recovered";
                        _snapshotIsRefresh = refresh;
                        _currentSession = response.Snapshot.Clone();
                        _localRounds?.SetPk(_currentSession.Status == PKSessionStatus.Running);
                        _latestSequence = _lastFightRankSequence = _currentSession.Sequence;
                        snapshot = _currentSession.Clone();
                    }
                }
                else if (response.Accepted &&
                         (string.Equals(response.Reason, "match_queued", StringComparison.Ordinal) ||
                          string.Equals(response.Reason, "match_requeued", StringComparison.Ordinal) ||
                          string.Equals(response.Reason, "already_queued", StringComparison.Ordinal)))
                {
                    _waitingForMatch = true;
                }
                else
                {
                    if (noActiveSession)
                    {
                        _localRounds?.SetPk(false);
                        _currentSession = null;
                        _noActiveSessionConfirmed = true;
                    }
                    _waitingForMatch = false;
                }
            }

            _mainThread.Post(() =>
            {
                StartResponseReceived?.Invoke(response);
                if (refresh)
                    BattleSnapshotRefreshed?.Invoke(snapshot);
                else if (snapshot != null)
                    BattleStarted?.Invoke(snapshot);
                else if (noActiveSession)
                    NoActiveSession?.Invoke();
            });
        }

        private void OnEndResponse(SubmitGiftResponse response, NetPacket packet)
        {
            // 主服拒绝主动认输时比赛仍在继续，不派发结束事件。
            if (!response.Accepted)
                return;
            lock (_stateGate)
            {
                if (_currentSession != null && _currentSession.SessionId != response.SessionId)
                    return;
                _localRounds?.SetPk(false);
                _noActiveSessionConfirmed = true;
                _currentSession = null;
                _waitingForMatch = false;
            }

            _mainThread.Post(() => BattleEnded?.Invoke(response));
        }

        /// <summary>正常指令推进快照。断线期间的出兵只交给当前局战斗层，不能再次覆盖计分、榜单或增益。</summary>
        private void OnSyncCommand(SyncCommand command, NetPacket packet)
        {
            SessionSnapshot session;
            bool queuedTroops;
            lock (_stateGate)
            {
                if (_currentSession != null && command.SessionId != _currentSession.SessionId)
                    return;
                queuedTroops = _currentSession?.Status == PKSessionStatus.Running &&
                    command.Gift?.TroopSpawns.Count > 0 && !string.IsNullOrEmpty(command.EventId);
                if (command.DeliveryOnly)
                {
                    if (!queuedTroops) return;
                    _mainThread.Post(() => DispatchTroops(command));
                    return;
                }
                // 仅保留收包时确实推进过游标的出兵。迟到旧包不能借下一次刷新变成补交。
                if (queuedTroops && command.Sequence <= _latestSequence) return;
                if (_currentSession != null)
                    _latestSequence = Math.Max(_latestSequence, command.Sequence);
                if (command.Status == PKSessionStatus.Ended)
                {
                    _localRounds?.SetPk(false);
                    _currentSession = null;
                    _noActiveSessionConfirmed = true;
                }
                else if (_currentSession != null && command.Gift != null &&
                         command.Gift.FightRank.Count > 0 && command.Sequence > _lastFightRankSequence)
                {
                    // 一条更新覆盖双方榜单。迟到的补发礼物可能不带榜单，不能清掉新排名。
                    _currentSession.FightRank.Clear();
                    _currentSession.FightRank.Add(command.Gift.FightRank.Clone());
                    _lastFightRankSequence = command.Sequence;
                }
                session = _currentSession;
            }
            _mainThread.Post(() =>
            {
                // 只在主线程派发时推进缓存。提前推进会令晚加载的场景跳过排队中的刷兵消息。
                bool covered;
                lock (_stateGate)
                {
                    covered = queuedTroops && !ReferenceEquals(session, _currentSession);
                    if (session != null && ReferenceEquals(session, _currentSession) &&
                        command.Sequence > session.Sequence)
                        ApplyToSnapshot(session, command);
                }
                if (covered) DispatchTroops(command);
                else SyncCommandReceived?.Invoke(command);
            });
        }

        /// <summary>只为同局保留已收的出兵。断线清空快照时还没有终局结论，交运行时等重绑。</summary>
        private void DispatchTroops(SyncCommand command)
        {
            bool waiting;
            lock (_stateGate)
            {
                waiting = _currentSession == null && !_noActiveSessionConfirmed;
                if (!waiting && (_currentSession?.Status != PKSessionStatus.Running ||
                    _currentSession.SessionId != command.SessionId ||
                    (!command.DeliveryOnly && _currentSession.Sequence < command.Sequence))) return;
            }
            var delivery = command.DeliveryOnly ? command : TroopsOnly(command);
            if (waiting) TroopsAwaitingRecovery?.Invoke(delivery);
            else SyncCommandReceived?.Invoke(delivery);
        }

        internal static SyncCommand TroopsOnly(SyncCommand source)
        {
            var delivery = source.Clone();
            delivery.DeliveryOnly = true;
            delivery.ScoreDelta = delivery.Gift.AddScore = 0;
            delivery.Gift.BuffChanges.Clear();
            delivery.Gift.FightRank.Clear();
            return delivery;
        }

        private static void ApplyToSnapshot(SessionSnapshot session, SyncCommand command)
        {
            session.Sequence = command.Sequence;
            session.Status = command.Status;
            session.ScoreA = command.ScoreA;
            session.ScoreB = command.ScoreB;
            if (command.MonsterSpawn != null)
            {
                session.BossSpawned = true;
                session.BossId = command.MonsterSpawn.MonsterId;
                session.BossMaxHp = command.MonsterSpawn.MonsterMaxHp;
                session.BossHp = command.MonsterSpawn.MonsterHp;
            }
            else if (command.MonsterDamage != null)
            {
                session.BossId = command.MonsterDamage.MonsterId;
                session.BossMaxHp = command.MonsterDamage.MonsterMaxHp;
                session.BossHp = command.MonsterDamage.MonsterHp;
            }
            else if (command.BossAttack != null)
            {
                session.BossId = command.BossAttack.BossId;
                session.BossMaxHp = command.BossAttack.BossMaxHp;
                session.BossHp = command.BossAttack.BossHp;
            }

            var changes = command.Gift?.BuffChanges ?? command.CampBuffChanged?.Changes;
            if (changes == null)
                return;
            var buffs = session.ActiveBuffs;
            foreach (var change in changes)
            {
                if (change.ChangeType == PKCampBuffChangeType.ClearAll)
                {
                    buffs.Clear();
                    continue;
                }
                var buff = change.Buff;
                if (buff == null)
                    continue;
                int i = 0;
                while (i < buffs.Count && (buffs[i].TargetSide != buff.TargetSide || buffs[i].BuffId != buff.BuffId))
                    i++;
                if (change.ChangeType == PKCampBuffChangeType.Removed)
                {
                    if (i < buffs.Count)
                        buffs.RemoveAt(i);
                }
                else if (i < buffs.Count)
                    buffs[i] = buff.Clone();
                else
                    buffs.Add(buff.Clone());
            }
        }

        private string RequireBoundRoom()
        {
            lock (_stateGate)
            {
                if (string.IsNullOrWhiteSpace(_anchorId) || string.IsNullOrWhiteSpace(_roomId))
                    throw new InvalidOperationException("Anchor must be bound before using PK operations.");

                return _roomId;
            }
        }

        private static void ValidateDuration(long durationMs)
        {
            if (durationMs <= 0 || durationMs > 3_600_000)
                throw new ArgumentOutOfRangeException(nameof(durationMs), "对局时长必须为正且不超过一小时。");
        }
    }
}
