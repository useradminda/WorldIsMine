using System;
using System.Collections.Generic;
using ClientProtocol;
using PlayerProtocol;
using UnityEngine;
using WorldIsMine.Net.Runtime;
using WorldIsMine.Net.Platform;
using WorldIsMine.Net.Services;

namespace WorldIsMine.Game.PK
{
    /// <summary>
    /// Converts server PK synchronization messages into game-layer events.
    /// Add this component to the battle scene and assign NetworkRuntime.
    /// </summary>
    public sealed class PkBattleNetworkAdapter : MonoBehaviour
    {
        [Serializable]
        public sealed class TroopUnitMapping
        {
            [Tooltip("Troop ID sent by the server.")]
            public uint troopId;

            [Tooltip("Unity SoliderCfg ID used by BattleEngine.CreateUnit.")]
            public int unitConfigId;
        }

        [Header("Dependencies")]
        [SerializeField] private NetworkRuntime networkRuntime;
        [SerializeField] private BattleEngine battleEngine;

        [Header("Side Mapping")]
        [SerializeField] private ECampType sideACamp = ECampType.Red;
        [SerializeField] private ECampType sideBCamp = ECampType.Blue;

        [Header("Troop -> Battle Unit")]
        [SerializeField] private bool createUnitsFromGifts = true;
        [Tooltip("正式直播时限制单帧创建数量，余量排队。联调时限制单次创建数量。")]
        [Min(1)]
        [SerializeField] private int maxUnitsPerGiftEvent = 100;
        [Tooltip("仅用于本地联调。正式直播使用主服下发的配置。")]
        [SerializeField] private TroopUnitMapping[] troopUnitMappings = Array.Empty<TroopUnitMapping>();

        [Header("Logging")]
        [SerializeField] private bool logGamePkEvents = true;

        private bool _subscribed;
        private bool _started;
        // 与直播入口等待适配器重新就绪的时限一致。
        private const float ResumeWindowSeconds = 10f;
        private float _resumeDeadline;
        private int _spawnGeneration;
        private readonly Dictionary<uint, int> _unitConfigIdByTroopId =
            new Dictionary<uint, int>();
        private readonly Dictionary<ulong, ECampType> _playerCamps =
            new Dictionary<ulong, ECampType>();
        private readonly HashSet<string> _spawnEvents = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<string, CampBuffState> _activeCampBuffs =
            new Dictionary<string, CampBuffState>(StringComparer.Ordinal);

        public string SessionId { get; private set; } = string.Empty;
        public long LastSequence { get; private set; } = -1;
        public long ScoreA { get; private set; }
        public long ScoreB { get; private set; }
        public string BossId { get; private set; } = string.Empty;
        public bool BossSpawned { get; private set; }
        public long BossHp { get; private set; }
        public long BossMaxHp { get; private set; }
        public PKSessionStatus Status { get; private set; } = PKSessionStatus.Created;
        public PKSide WinnerSide { get; private set; }
        public bool BattleRunning => Status == PKSessionStatus.Running;
        public IReadOnlyCollection<CampBuffState> ActiveCampBuffs => _activeCampBuffs.Values;

        public event Action<SessionSnapshot> BattleStarted;
        // 同步血条、存活状态等表现。恢复时不重放开局、伤害或礼物动画。
        public event Action<SessionSnapshot> BattleSnapshotRefreshed;
        public event Action<SyncCommand> SyncReceived;
        public event Action<GiftSyncPayload> GiftReceived;
        public event Action<GiftSyncPayload, GiftTroopSpawnData> TroopSpawnReceived;
        public event Action<AttackSyncPayload> AttackReceived;
        public event Action<MonsterSpawnSyncPayload> MonsterSpawnReceived;
        public event Action<MonsterDamageSyncPayload> MonsterDamageReceived;
        public event Action<BuffApplySyncPayload> BuffApplyReceived;
        public event Action<CampBuffChange> CampBuffChanged;
        public event Action<BossAttackSyncPayload> BossAttackReceived;
        public event Action<WinSyncPayload> WinReceived;
        public event Action<EndSyncPayload> EndReceived;
        public event Action<SubmitGiftResponse> BattleEnded;

        private void Awake()
        {
            RebuildTroopUnitMappings();

            if (networkRuntime == null)
                networkRuntime = FindObjectOfType<NetworkRuntime>();
            if (battleEngine == null)
                battleEngine = FindObjectOfType<BattleEngine>();
        }

        private void OnEnable()
        {
            // 整个战斗对象停用期间队列也可能停止更新，恢复时仍须执行超时判定。
            if (_resumeDeadline > 0 && Time.unscaledTime >= _resumeDeadline) _spawnGeneration++;
            _resumeDeadline = 0;
            Subscribe();
            if (_started)
                RestoreCurrentSession();
        }

        private void Start()
        {
            // Covers a NetworkRuntime instantiated after this component's Awake.
            if (!_subscribed)
            {
                if (networkRuntime == null)
                    networkRuntime = FindObjectOfType<NetworkRuntime>();
                Subscribe();
            }

            _started = true;
            if (string.IsNullOrEmpty(SessionId))
                RestoreCurrentSession();
        }

        /// <summary>晚接入的场景读取缓存快照。补交触发时只恢复同一局仍在运行的快照。</summary>
        private void RestoreCurrentSession(string deliverySession = null)
        {
            var pk = networkRuntime?.Client?.Pk;
            if (pk == null)
                return;
            SessionSnapshot current = pk.GetCurrentSession(out bool isRefresh, out bool noActiveSession);
            if (deliverySession != null &&
                (current?.Status != PKSessionStatus.Running || current.SessionId != deliverySession)) return;
            // 退订期间可能错过无局通知。查局尚未返回时保留原局的进度和去重记录。
            if (noActiveSession)
            {
                if (BattleRunning || battleEngine != null && battleEngine.LiveBattle.IsPk) ResetSession();
                return;
            }
            ApplyBattleSnapshot(current, isRefresh);
        }

        private void OnDisable()
        {
            _resumeDeadline = Time.unscaledTime + ResumeWindowSeconds;
            Unsubscribe();
        }

        private void OnValidate()
        {
            maxUnitsPerGiftEvent = Math.Max(1, maxUnitsPerGiftEvent);
            RebuildTroopUnitMappings();
        }

        private void Subscribe()
        {
            if (_subscribed || networkRuntime == null)
                return;

            networkRuntime.SessionTerminated += OnSessionTerminated;
            // 离线期间可能错过终局同步。重连确认无局后恢复普通礼物处理，保留观众阵营。
            networkRuntime.NoActivePkSession += ResetSession;
            networkRuntime.PkBattleStarted += OnBattleStarted;
            networkRuntime.PkBattleSnapshotRefreshed += OnSnapshotRefreshed;
            networkRuntime.PkSyncReceived += OnSyncReceived;
            networkRuntime.PkBattleEnded += OnBattleEnded;
            networkRuntime.PlayerCampSelected += OnPlayerCampSelected;
            networkRuntime.PlayerCampsRestored += RestoreCamps;
            networkRuntime.ValidateGiftAssets = ValidateGiftAssets;
            networkRuntime.PlayerLeft += OnPlayerLeft;
            networkRuntime.PlayerGifted += OnLocalPlayerGifted;
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed || networkRuntime == null)
                return;

            networkRuntime.SessionTerminated -= OnSessionTerminated;
            networkRuntime.NoActivePkSession -= ResetSession;
            networkRuntime.PkBattleStarted -= OnBattleStarted;
            networkRuntime.PkBattleSnapshotRefreshed -= OnSnapshotRefreshed;
            networkRuntime.PkSyncReceived -= OnSyncReceived;
            networkRuntime.PkBattleEnded -= OnBattleEnded;
            networkRuntime.PlayerCampSelected -= OnPlayerCampSelected;
            networkRuntime.PlayerCampsRestored -= RestoreCamps;
            if (networkRuntime.ValidateGiftAssets == ValidateGiftAssets) networkRuntime.ValidateGiftAssets = null;
            networkRuntime.PlayerLeft -= OnPlayerLeft;
            networkRuntime.PlayerGifted -= OnLocalPlayerGifted;
            _subscribed = false;
        }

        private void OnSessionTerminated(AnchorSessionStartResult result)
        {
            _spawnGeneration++;
            if (battleEngine != null) battleEngine.LiveBattle.CancelWaiting();
            _playerCamps.Clear();
            ResetSession();
        }

        private void OnBattleStarted(SessionSnapshot snapshot)
        {
            ApplyBattleSnapshot(snapshot, false);
        }

        private void OnSnapshotRefreshed(SessionSnapshot snapshot)
        {
            ApplyBattleSnapshot(snapshot, true);
        }

        private void ApplyBattleSnapshot(SessionSnapshot snapshot, bool refresh)
        {
            if (snapshot == null || string.IsNullOrEmpty(snapshot.SessionId))
                return;

            bool sameSession = SessionId == snapshot.SessionId;
            if (!sameSession) _spawnEvents.Clear();
            if (sameSession && (snapshot.Sequence < LastSequence || Status == PKSessionStatus.Ended))
                return;

            bool alreadySpawned = sameSession && BossSpawned && BossId == snapshot.BossId;
            var previousBuffs = sameSession ? new Dictionary<string, CampBuffState>(_activeCampBuffs) : null;
            SessionId = snapshot.SessionId;
            LastSequence = snapshot.Sequence;
            ScoreA = snapshot.ScoreA;
            ScoreB = snapshot.ScoreB;
            Status = snapshot.Status;
            WinnerSide = PKSide.Unknown;
            if (LivePlatform.Required && battleEngine != null && BattleRunning)
            {
                if (!sameSession) _spawnGeneration++;
                battleEngine.BeginLivePk(SessionId);
            }
            else if (Status == PKSessionStatus.Ended)
                FinishLivePk();
            SetBoss(snapshot.BossId, snapshot.BossMaxHp, snapshot.BossHp, snapshot.BossSpawned);
            _activeCampBuffs.Clear();
            foreach (CampBuffState buff in snapshot.ActiveBuffs)
            {
                if (buff != null)
                    _activeCampBuffs[BuildBuffKey(buff)] = buff.Clone();
            }

            Log(
                $"BattleSnapshot SessionId={SessionId}, Sequence={LastSequence}, " +
                $"Score={ScoreA}:{ScoreB}, Status={Status}, " +
                $"ActiveCampBuffs={_activeCampBuffs.Count}");
            foreach (CampBuffState buff in _activeCampBuffs.Values)
                LogBuffState("Snapshot", buff, string.Empty);
            if (refresh || sameSession)
            {
                NotifyBuffDifferences(previousBuffs);
                BattleSnapshotRefreshed?.Invoke(snapshot);
            }
            else
                BattleStarted?.Invoke(snapshot);

            // 未出现时也可能满血，已被击杀的 Boss 不得因重连而复活。
            if (!alreadySpawned && BattleRunning && BossSpawned && BossHp > 0 && BossId.Length > 0)
                MonsterSpawnReceived?.Invoke(new MonsterSpawnSyncPayload
                {
                    MonsterId = BossId, MonsterMaxHp = BossMaxHp, MonsterHp = BossHp, Status = Status
                });
        }

        private void SetBoss(string id, long maxHp, long hp, bool spawned)
        {
            BossId = id;
            BossMaxHp = maxHp;
            BossHp = hp;
            BossSpawned = spawned;
        }

        private void NotifyBuffDifferences(Dictionary<string, CampBuffState> previous)
        {
            // 先替换整份状态，再派发差异，回调查询到的始终是恢复后的阵营增益。
            void Notify(PKCampBuffChangeType type, CampBuffState buff)
            {
                CampBuffChanged?.Invoke(new CampBuffChange
                {
                    ChangeType = type, Buff = buff.Clone(), Reason = "reconnect_recovered"
                });
            }

            if (previous != null)
                foreach (var pair in previous)
                    if (!_activeCampBuffs.TryGetValue(pair.Key, out var current) ||
                        current.InstanceId != pair.Value.InstanceId)
                        Notify(PKCampBuffChangeType.Removed, pair.Value);

            foreach (var pair in _activeCampBuffs)
            {
                if (previous == null || !previous.TryGetValue(pair.Key, out var prior) ||
                    prior.InstanceId != pair.Value.InstanceId)
                    Notify(PKCampBuffChangeType.Applied, pair.Value);
                else if (!prior.Equals(pair.Value))
                    Notify(PKCampBuffChangeType.Refreshed, pair.Value);
            }
        }

        /// <summary>同局已交付的出兵按事件号去重。补交包不得回退快照序号或重复更新战斗状态。</summary>
        private void OnSyncReceived(SyncCommand command)
        {
            if (command?.DeliveryOnly == true)
            {
                if (command.Gift == null || string.IsNullOrEmpty(command.EventId) ||
                    string.IsNullOrEmpty(command.SessionId)) return;
                // 动态挂载时 OnEnable 已订阅，Start 可能尚未加载快照。不得借补交重开已结束的局。
                if (!_started && Status == PKSessionStatus.Created && string.IsNullOrEmpty(SessionId))
                    RestoreCurrentSession(command.SessionId);
                if (BattleRunning && command.SessionId == SessionId && _spawnEvents.Add(command.EventId))
                    HandleGift(command.Gift, command.EventId, deliveryOnly: true);
                return;
            }
            if (command == null || !Accept(command))
                return;

            ScoreA = command.ScoreA;
            ScoreB = command.ScoreB;
            Status = command.Status;

            Log(
                $"Sync SessionId={command.SessionId}, Sequence={command.Sequence}, " +
                $"Kind={command.CommandKind}, Side={command.SourceSide}, " +
                $"Score={ScoreA}:{ScoreB}, Reason={command.Reason}");

            SyncReceived?.Invoke(command);

            switch (command.PayloadCase)
            {
                case SyncCommand.PayloadOneofCase.Gift:
                    if (!string.IsNullOrEmpty(command.EventId) &&
                        !_spawnEvents.Add(command.EventId)) break;
                    HandleGift(command.Gift, command.EventId);
                    break;
                case SyncCommand.PayloadOneofCase.Attack:
                    AttackReceived?.Invoke(command.Attack);
                    break;
                case SyncCommand.PayloadOneofCase.MonsterSpawn:
                    var spawn = command.MonsterSpawn;
                    bool seen = BossSpawned && BossId == spawn.MonsterId;
                    SetBoss(spawn.MonsterId, spawn.MonsterMaxHp, spawn.MonsterHp, true);
                    if (!seen && BossHp > 0)
                        MonsterSpawnReceived?.Invoke(spawn);
                    break;
                case SyncCommand.PayloadOneofCase.MonsterDamage:
                    var damage = command.MonsterDamage;
                    SetBoss(damage.MonsterId, damage.MonsterMaxHp, damage.MonsterHp, BossSpawned);
                    MonsterDamageReceived?.Invoke(command.MonsterDamage);
                    break;
                case SyncCommand.PayloadOneofCase.BuffApply:
                    BuffApplyReceived?.Invoke(command.BuffApply);
                    break;
                case SyncCommand.PayloadOneofCase.CampBuffChanged:
                    HandleCampBuffChanges(command.CampBuffChanged?.Changes);
                    break;
                case SyncCommand.PayloadOneofCase.BossAttack:
                    var attack = command.BossAttack;
                    SetBoss(attack.BossId, attack.BossMaxHp, attack.BossHp, BossSpawned);
                    BossAttackReceived?.Invoke(command.BossAttack);
                    break;
                case SyncCommand.PayloadOneofCase.Win:
                    HandleWin(command.Win);
                    break;
                case SyncCommand.PayloadOneofCase.End:
                    HandleEnd(command.End);
                    break;
                case SyncCommand.PayloadOneofCase.None:
                    Debug.LogWarning(
                        $"[PK][Game] Sync has no typed payload. " +
                        $"Kind={command.CommandKind}, EventId={command.EventId}");
                    break;
                default:
                    Debug.LogWarning(
                        $"[PK][Game] Unsupported payload: {command.PayloadCase}");
                    break;
            }
        }

        private bool Accept(SyncCommand command)
        {
            if (string.IsNullOrWhiteSpace(command.SessionId))
            {
                Debug.LogWarning("[PK][Game] Ignored sync without SessionId.");
                return false;
            }

            if (string.IsNullOrEmpty(SessionId))
            {
                SessionId = command.SessionId;
                LastSequence = -1;
            }
            else if (!string.Equals(SessionId, command.SessionId, StringComparison.Ordinal))
            {
                Debug.LogWarning(
                    $"[PK][Game] Ignored sync from another session. " +
                    $"Current={SessionId}, Received={command.SessionId}");
                return false;
            }

            if (command.Sequence <= LastSequence)
            {
                Debug.LogWarning(
                    $"[PK][Game] Ignored duplicate/out-of-order sync. " +
                    $"SessionId={SessionId}, Last={LastSequence}, Received={command.Sequence}");
                return false;
            }

            LastSequence = command.Sequence;
            return true;
        }

        /// <summary>同一 PK 同步只应用一次，正式礼物使用当前主服下发的出兵规则。</summary>
        private void HandleGift(GiftSyncPayload gift, string eventId, bool deliveryOnly = false)
        {
            if (gift == null)
                return;

            if (!deliveryOnly)
            {
                GiftReceived?.Invoke(gift);
                HandleCampBuffChanges(gift.BuffChanges);
            }
            if (LivePlatform.Required)
            {
                var spawn = gift.TroopSpawns.Count == 0 ? null : gift.TroopSpawns[0];
                networkRuntime.DeliverLiveGift(gift.SourceRoomId, eventId, gift.ViewerName, gift.GiftId,
                    gift.GiftCount, spawn, (rule, current, done) =>
                    {
                        if (gift.TroopSpawns.Count != 1 || (gift.SourceSide != PKSide.A && gift.SourceSide != PKSide.B))
                        {
                            done(false);
                            return;
                        }
                        TroopSpawnReceived?.Invoke(gift, spawn);
                        string match = SessionId;
                        QueueLiveTroops(rule, ResolveCamp(gift.SourceSide), spawn.TroopCount,
                            () => BattleRunning && SessionId == match && current(), done);
                    });
                return;
            }
            if (gift.TroopSpawns.Count == 0)
            {
                Log(
                    $"Gift has no troop spawn. GiftId={gift.GiftId}, " +
                    $"PlayerId={gift.PlayerId}");
                return;
            }

            foreach (GiftTroopSpawnData spawn in gift.TroopSpawns)
            {
                TroopSpawnReceived?.Invoke(gift, spawn);
                Log(
                    $"TroopSpawn GiftId={gift.GiftId}, PlayerId={gift.PlayerId}, " +
                    $"TroopId={spawn.TroopId}, TroopLevel={spawn.TroopLevel}, " +
                    $"TroopCount={spawn.TroopCount}, Side={gift.SourceSide}");
                CreateGiftTroops(gift, spawn);
            }
        }

        private void CreateGiftTroops(GiftSyncPayload gift, GiftTroopSpawnData spawn)
        {
            if (gift.SourceSide != PKSide.A && gift.SourceSide != PKSide.B)
            {
                Debug.LogWarning(
                    $"[PK][Game] Cannot create troop for unknown side. " +
                    $"TroopId={spawn.TroopId}, Side={gift.SourceSide}");
                return;
            }

            ECampType camp = ResolveCamp(gift.SourceSide);
            CreateTroops(
                spawn,
                camp,
                gift.PlayerId,
                $"PK GiftId={gift.GiftId}");
        }

        /// <summary>同房顶号或断线重新绑定时，用房间快照覆盖旧阵营，再处理增量。</summary>
        private void RestoreCamps(ClientBindResponse bind)
        {
            if (!LivePlatform.Required) return;
            _playerCamps.Clear();
            foreach (var pair in bind.PlayerCamps)
                if (pair.Value == LivePlayerCamp.Red || pair.Value == LivePlayerCamp.Blue)
                    _playerCamps[pair.Key] = pair.Value == LivePlayerCamp.Red ? ECampType.Red : ECampType.Blue;
        }

        /// <summary>本包中必须有有效的礼物图标和已配置的出兵模型。</summary>
        private bool ValidateGiftAssets(GameGiftConfig rule)
        {
            var display = GiftCfgConfig.Ins.SearchById(rule.DisplayId);
            if (display == null || string.IsNullOrWhiteSpace(display.name) || string.IsNullOrWhiteSpace(display.Img) ||
                UITextureFactory.Load(display.Img) == null) return false;
            return rule.TroopId == 0 || (createUnitsFromGifts && battleEngine != null &&
                ValidUnit(rule.RedUnitId) && ValidUnit(rule.BlueUnitId));
        }

        /// <summary>只接受可创建的单位，排除城门和占位玩家配置。</summary>
        private static bool ValidUnit(int id)
        {
            var row = SoliderCfgConfig.Ins.SearchById(id);
            return row != null && row.moveSpeed > 0 &&
                !string.IsNullOrWhiteSpace(row.prefab) && Resources.Load<GameObject>(row.prefab) != null;
        }

        /// <summary>按现有容量和单帧上限分批出兵，整笔礼物全部创建后才确认。</summary>
        private void QueueLiveTroops(GameGiftConfig rule, ECampType camp, int count, Func<bool> current, Action<bool> done,
            LocalGiftRounds.Receipt receipt = default)
        {
            if (battleEngine == null || count <= 0 ||
                (camp != ECampType.Red && camp != ECampType.Blue))
            {
                Debug.LogWarning($"[DY] 礼物 {rule.Id} 无法完整出兵，数量 {count}，未确认履约。");
                done(false);
                return;
            }
            int unitId = camp == ECampType.Red ? rule.RedUnitId : rule.BlueUnitId;
            var engine = battleEngine;
            var runtime = networkRuntime;
            int generation = _spawnGeneration;
            string match = BattleRunning ? SessionId : null;
            int batchLimit = Math.Max(1, maxUnitsPerGiftEvent);
            // 只允许原适配器在同场同局继续，顶号、战斗结束、替换组件及超时均撤销余量。
            bool Valid() => this != null && generation == _spawnGeneration &&
                runtime != null && runtime == networkRuntime && engine != null && engine == battleEngine &&
                !engine.IsBattleFinished && engine.LiveBattle.SessionId == match && current() &&
                (isActiveAndEnabled
                    ? ReferenceEquals(runtime.ValidateGiftAssets?.Target, this)
                    : runtime.ValidateGiftAssets == null && Time.unscaledTime < _resumeDeadline);
            void Enqueue(bool allowed)
            {
                if (!allowed || !Valid() || (match == null &&
                    !runtime.Client.Player.LocalRounds.CanDeliver(receipt, LocalGiftRounds.Now)))
                {
                    done(false);
                    return;
                }
                UnitManager.Instance.EnqueueSpawn(unitId, camp, count,
                    valid: Valid, paused: () => this != null && !isActiveAndEnabled,
                    completed: done, batchLimit: batchLimit);
            }

            // 清场会清除旧战场的出兵队列。驻留期间新收到的普通礼物另存，仍须全部生成才完成。
            if ((!engine.IsBattleStarted || engine.IsBattleFinished) && match == null)
            {
                if (receipt.DuringBattle || !engine.LiveBattle.WaitForLocalRound(Enqueue, receipt.ReceivedAt))
                {
                    Debug.LogWarning("[DY] 等待开局期间普通场出兵无法暂存，未确认履约。");
                    done(false);
                }
                return;
            }
            Enqueue(true);
        }

        /// <summary>更新收到的观众选队结果。</summary>
        private void OnPlayerCampSelected(LivePlayerCampSelectedNotify notify)
        {
            if (notify == null)
                return;

            switch (notify.Camp)
            {
                case LivePlayerCamp.Red:
                    _playerCamps[notify.PlayerId] = ECampType.Red;
                    break;
                case LivePlayerCamp.Blue:
                    _playerCamps[notify.PlayerId] = ECampType.Blue;
                    break;
                default:
                    _playerCamps.Remove(notify.PlayerId);
                    break;
            }
        }

        private void OnPlayerLeft(LivePlayerLeaveNotify notify)
        {
            if (notify != null)
                _playerCamps.Remove(notify.PlayerId);
        }

        /// <summary>正式直播以送达时的服务端阵营为准，禁止用旧房间或缺省阵营代替。</summary>
        private void OnLocalPlayerGifted(LivePlayerGiftNotify notify, LocalGiftRounds.Receipt receipt)
        {
            if (LivePlatform.Required)
            {
                // 查局结果可能已缓存，但主线程尚未派发无局通知。只在结论明确时撤销旧战斗状态。
                if ((BattleRunning || battleEngine != null && battleEngine.LiveBattle.IsPk) &&
                    networkRuntime.Client.Pk.GetCurrentSession(out _, out bool idle) == null && idle)
                    ResetSession();
                networkRuntime.DeliverLiveGift(notify.RoomId, notify.EventId, "", notify.GiftId, notify.GiftCount,
                    notify.TroopSpawn, (rule, current, done) =>
                    {
                        if (BattleRunning || (notify.Camp != LivePlayerCamp.Red && notify.Camp != LivePlayerCamp.Blue))
                        {
                            done(false);
                            return;
                        }
                        var side = notify.Camp == LivePlayerCamp.Red ? ECampType.Red : ECampType.Blue;
                        QueueLiveTroops(rule, side, notify.TroopSpawn.TroopCount,
                            () => !BattleRunning && current(), done, receipt);
                    });
                return;
            }
            if (notify?.TroopSpawn == null)
                return;

            // PK-running gifts arrive through SyncCommand for both sides.
            if (BattleRunning)
            {
                Log(
                    $"Ignored local gift troop while PK is running. EventId={notify.EventId}, " +
                    $"TroopId={notify.TroopSpawn.TroopId}");
                return;
            }

            if (!_playerCamps.TryGetValue(notify.PlayerId, out ECampType camp))
            {
                Debug.LogWarning(
                    $"[PK][Game] Local gift cannot create troops before camp selection. " +
                    $"PlayerId={notify.PlayerId}, EventId={notify.EventId}, " +
                    $"TroopId={notify.TroopSpawn.TroopId}");
                return;
            }

            CreateTroops(
                notify.TroopSpawn,
                camp,
                notify.PlayerId,
                $"Local GiftId={notify.GiftId}, EventId={notify.EventId}");
        }

        private void CreateTroops(
            GiftTroopSpawnData spawn,
            ECampType camp,
            ulong playerId,
            string source)
        {
            if (!createUnitsFromGifts)
            {
                Log($"Troop creation is disabled. TroopId={spawn.TroopId}, Source={source}");
                return;
            }

            if (!TryResolveUnitConfigId(spawn.TroopId, out int unitConfigId))
            {
                Debug.LogWarning(
                    $"[PK][Game] No Unity unit mapping for server TroopId={spawn.TroopId}; " +
                    "the troop event was dispatched but no unit was created.");
                return;
            }

            if (spawn.TroopCount <= 0)
            {
                Debug.LogWarning(
                    $"[PK][Game] Ignored invalid troop count. " +
                    $"TroopId={spawn.TroopId}, TroopCount={spawn.TroopCount}");
                return;
            }

            if (battleEngine == null)
                battleEngine = FindObjectOfType<BattleEngine>();
            if (battleEngine == null)
            {
                Debug.LogWarning(
                    $"[PK][Game] BattleEngine is unavailable; TroopId={spawn.TroopId} " +
                    "cannot create units.");
                return;
            }

            int unitCount = Math.Min(spawn.TroopCount, Math.Max(1, maxUnitsPerGiftEvent));
            try
            {
                battleEngine.CreateUnit(unitConfigId, camp, unitCount);
                Log(
                    $"TroopSpawn created units. ServerTroopId={spawn.TroopId}, " +
                    $"UnitConfigId={unitConfigId}, TroopLevel={spawn.TroopLevel}, " +
                    $"UnitCount={unitCount}, Camp={camp}, PlayerId={playerId}, Source={source}");
            }
            catch (Exception exception)
            {
                Debug.LogError(
                    $"[PK][Game] TroopSpawn creation failed. ServerTroopId={spawn.TroopId}, " +
                    $"UnitConfigId={unitConfigId}, UnitCount={unitCount}, Camp={camp}, " +
                    $"PlayerId={playerId}, Source={source}, Error={exception}");
            }
        }

        public bool TryResolveUnitConfigId(uint troopId, out int unitConfigId)
        {
            if (_unitConfigIdByTroopId.Count == 0)
                RebuildTroopUnitMappings();

            return _unitConfigIdByTroopId.TryGetValue(troopId, out unitConfigId);
        }

        public void RebuildTroopUnitMappings()
        {
            _unitConfigIdByTroopId.Clear();

            // 本地联调仅使用显式配置。正式模式通过服务器核准的礼物表决定两侧单位。
            if (troopUnitMappings == null)
                return;

            foreach (TroopUnitMapping mapping in troopUnitMappings)
            {
                if (mapping == null || mapping.troopId == 0 || mapping.unitConfigId <= 0)
                    continue;

                _unitConfigIdByTroopId[mapping.troopId] = mapping.unitConfigId;
            }
        }

        private void HandleCampBuffChanges(IEnumerable<CampBuffChange> changes)
        {
            if (changes == null)
                return;

            foreach (CampBuffChange change in changes)
            {
                if (change == null)
                    continue;

                if (change.ChangeType == PKCampBuffChangeType.ClearAll)
                {
                    _activeCampBuffs.Clear();
                    Log($"CampBuff ClearAll Reason={change.Reason}");
                    CampBuffChanged?.Invoke(change);
                    continue;
                }

                CampBuffState buff = change.Buff;
                if (buff == null)
                    continue;

                string key = BuildBuffKey(buff);
                if (change.ChangeType == PKCampBuffChangeType.Removed)
                    _activeCampBuffs.Remove(key);
                else
                    _activeCampBuffs[key] = buff.Clone();

                LogBuffState(change.ChangeType.ToString(), buff, change.Reason);
                CampBuffChanged?.Invoke(change);
            }
        }

        private static string BuildBuffKey(CampBuffState buff)
        {
            return $"{(int)buff.TargetSide}:{buff.BuffId}";
        }

        private void LogBuffState(string operation, CampBuffState buff, string reason)
        {
            Log(
                $"CampBuff {operation} InstanceId={buff.InstanceId}, BuffId={buff.BuffId}, " +
                $"Name={buff.BuffName}, Level={buff.BuffLevel}, TargetSide={buff.TargetSide}, " +
                $"SourceSide={buff.SourceSide}, PlayerId={buff.SourcePlayerId}, " +
                $"Stacks={buff.StackCount}, Duration={buff.DurationMs}, " +
                $"Start={buff.StartTimeMs}, Expire={buff.ExpireTimeMs}, " +
                $"Version={buff.Version}, Effect={buff.EffectType}:{buff.EffectValue}, Reason={reason}");
        }

        private void HandleWin(WinSyncPayload win)
        {
            if (win == null)
                return;

            WinnerSide = win.WinnerSide;
            ScoreA = win.ScoreA;
            ScoreB = win.ScoreB;
            Status = win.Status;
            FinishLivePk();
            WinReceived?.Invoke(win);
        }

        private void HandleEnd(EndSyncPayload end)
        {
            if (end == null)
                return;

            WinnerSide = end.WinnerSide;
            ScoreA = end.ScoreA;
            ScoreB = end.ScoreB;
            Status = end.Status;
            FinishLivePk();
            SetBoss(string.Empty, 0, 0, false);
            _activeCampBuffs.Clear();
            EndReceived?.Invoke(end);
        }

        private void FinishLivePk()
        {
            if (!LivePlatform.Required || battleEngine == null || Status != PKSessionStatus.Ended) return;
            var winner = WinnerSide == PKSide.A || WinnerSide == PKSide.B
                ? ResolveCamp(WinnerSide) : ECampType.NoWinner;
            battleEngine.EndLivePk(SessionId, winner);
        }

        private void OnBattleEnded(SubmitGiftResponse response)
        {
            if (response == null ||
                (!string.IsNullOrEmpty(SessionId) && response.SessionId != SessionId))
                return;

            Log(
                $"BattleEnded SessionId={response.SessionId}, " +
                $"Accepted={response.Accepted}, Reason={response.Reason}");
            BattleEnded?.Invoke(response);

            if (response.Accepted)
                ResetSession();
        }

        public ECampType ResolveCamp(PKSide side)
        {
            switch (side)
            {
                case PKSide.A:
                    return sideACamp;
                case PKSide.B:
                    return sideBCamp;
                default:
                    Debug.LogWarning(
                        $"[PK][Game] Side={side} has no camp mapping; using Side A camp.");
                    return sideACamp;
            }
        }

        public void ResetSession()
        {
            // 重挂可能只拿到无局结论，没有胜方信息。不能按本地血量猜测，也不能保留旧局门禁。
            if (LivePlatform.Required && battleEngine != null && battleEngine.LiveBattle.IsPk)
                battleEngine.EndLivePk(battleEngine.LiveBattle.SessionId, ECampType.NoWinner);
            _spawnEvents.Clear();
            SessionId = string.Empty;
            LastSequence = -1;
            ScoreA = 0;
            ScoreB = 0;
            Status = PKSessionStatus.Created;
            WinnerSide = PKSide.Unknown;
            SetBoss(string.Empty, 0, 0, false);
            _activeCampBuffs.Clear();
        }

        private void Log(string message)
        {
            if (logGamePkEvents)
                Debug.Log($"[PK][Game] {message}");
        }
    }
}
