using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using ClientProtocol;
using Google.Protobuf;
using PlayerProtocol;
using UnityEngine;
using WorldIsMine.Net.Config;
using WorldIsMine.Net.Protocol;
using WorldIsMine.Net.Services;
using WorldIsMine.Net.Transport;

namespace WorldIsMine.Net.Runtime
{
    /// <summary>负责游戏网络与 Unity 主线程的衔接，在平台确认推送就绪后开放主播操作。</summary>
    public sealed class NetworkRuntime : MonoBehaviour
    {
        [Header("Connection")]
        [SerializeField] private NetworkConfig network = new NetworkConfig();
        [Header("DY Anchor")]
        [SerializeField] private bool testMode = true;
        [SerializeField] private string testIdentityMarkdownPath = "dy-test-identity.md";
        [SerializeField] private bool connectOnStart = false;
        [SerializeField] private bool showLiveTestPanel = true;
        [SerializeField] private bool showEquipmentGmPanel = true;
        [SerializeField] private bool showRuntimeLogPanel = true;
        [Header("PK")]
        [SerializeField] private bool autoMatchAfterBind = false;
        [SerializeField] private int defaultPkDurationSeconds = 300;
        [SerializeField] private bool showPkMatchBanner = true;
        [Header("Logging")]
        [SerializeField] private bool logPkProtocolDetails = true;
        [SerializeField] private bool logPlayerProtocolDetails = true;
        [SerializeField] private bool logEquipmentProtocolDetails = true;

        private MainThreadDispatcher _mainThread;
        private AnchorSessionStartResult _platformReadySession;
        private BindOptions _liveIdentity;
        private BindOptions _dispatchedIdentity;
        private AnchorSessionStartResult _previousBinding;
        private CancellationToken _sessionLifetime;
        private readonly HashSet<string> _localGiftIds = new HashSet<string>(StringComparer.Ordinal);
        private readonly Queue<string> _localGiftOrder = new Queue<string>();
        // 单次重绑最多补交 2048 条离线出兵和 128 条乱序指令，另留空间接收切场期间的新礼物。
        private const int AdapterGiftLimit = 4096;
        private readonly Queue<(LivePlayerGiftNotify Local, SyncCommand Pk, LocalGiftRounds.Receipt Receipt)> _waitingForAdapter =
            new Queue<(LivePlayerGiftNotify, SyncCommand, LocalGiftRounds.Receipt)>();
        private Func<GameGiftConfig, bool> _validateGiftAssets;
        private AnchorSessionStartResult _validatedGifts;
        private AnchorSessionStartResult _dispatchedConfiguration;
        private bool _adapterOverflow;

        public static NetworkRuntime Instance { get; private set; }
        public NetworkClient Client { get; private set; }
        public NetworkTransportMode TransportMode => network.TransportMode;
        public string WebSocketUrl => network.GetEffectiveWebSocketUrl();
        public string CurrentEndpoint => network.GetEndpointSummary();
        public AnchorSessionStartResult LastStartResult => Client?.LastStartResult;
        public bool ReadyForPlatformPush => Client?.IsGameConfigReady == true;
        public bool IsAnchorSessionReady => ReadyForPlatformPush &&
            (!Platform.LivePlatform.Required || ReferenceEquals(_validatedGifts, LastStartResult)) &&
            (testMode || ReferenceEquals(_platformReadySession, LastStartResult));

        /// <summary>保留同一直播场次的操作意图。短暂断线和换票不改变身份，换房、顶号或销毁后失效。</summary>
        public Func<bool> CaptureLiveSession()
        {
            var identity = _liveIdentity;
            return () => this != null && Instance == this && identity != null &&
                ReferenceEquals(identity, _liveIdentity) && !_sessionLifetime.IsCancellationRequested &&
                LastStartResult?.TerminationMessage == null;
        }

        public bool TestMode => testMode;
        public string TestIdentityPath => ResolveTestIdentityPath();
        public bool PkProtocolDetailsEnabled
        {
            get => logPkProtocolDetails;
            set => logPkProtocolDetails = value;
        }
        public event Action<AnchorSessionStartResult> SessionTerminated;
        public event Action<SessionSnapshot> PkBattleStarted;
        public event Action<SessionSnapshot> PkBattleSnapshotRefreshed;
        public event Action NoActivePkSession;
        public event Action<SubmitGiftResponse> PkBattleEnded;
        public event Action<SyncCommand> PkSyncReceived;
        public event Action<LivePlayerEnterNotify> PlayerEntered;
        public event Action<LivePlayerLeaveNotify> PlayerLeft;
        public event Action<LivePlayerCampSelectedNotify> PlayerCampSelected;
        public event Action<ClientBindResponse> PlayerCampsRestored;
        public event Action<LivePlayerGiftNotify, LocalGiftRounds.Receipt> PlayerGifted;
        /// <summary>只有业务处理完成才交给展示层。正式模式传已核准的 Unity 展示编号。</summary>
        public event Action<string, string, string, int> GiftConfirmed;
        public event Action<string> GiftRejected;
        public Func<GameGiftConfig, bool> ValidateGiftAssets
        {
            get => _validateGiftAssets;
            set
            {
                _validateGiftAssets = value;
                _validatedGifts = null;
            }
        }
        private bool GiftAdapterAttached => ValidateGiftAssets != null && PlayerGifted != null && PkSyncReceived != null;
        public event Action<LiveClientTestResponse> LiveTestResponseReceived;
        public event Action<S2CEquipmentQueryResponse> EquipmentQueryResponseReceived;
        public event Action<S2CEquipmentCreateResponse> EquipmentCreateResponseReceived;
        public event Action<S2CEquipmentUpgradeResponse> EquipmentUpgradeResponseReceived;
        public event Action<S2CEquipmentEquipResponse> EquipmentEquipResponseReceived;
        public event Action<S2CEquipmentUnequipResponse> EquipmentUnequipResponseReceived;
        public event Action<S2CEquipmentChangedNotify> EquipmentChanged;

        /// <summary>每次重绑或重挂战斗适配器均重验资源。仅适配器尚未接入时允许短暂等待。</summary>
        internal bool TryValidateLiveGifts()
        {
            if (!GiftAdapterAttached) return false;
            var session = LastStartResult;
            if (session?.Success != true) return false;
            if (ReferenceEquals(_validatedGifts, session)) return true;
            var config = Client.CurrentGameConfig;
            int enabled = 0;
            foreach (var gift in config.Gifts)
            {
                if (gift.DisplayId == 0) continue;
                if (ValidateGiftAssets?.Invoke(gift) != true)
                    throw new InvalidDataException($"礼物资源未就绪，编号 {gift.Id}。");
                enabled++;
            }
            if (enabled == 0) throw new InvalidDataException("没有已核准的礼物映射。");
            _validatedGifts = session;
            return true;
        }

        /// <summary>出兵由战斗层回报最终结果。换场后忽略旧队列回调，PK 对方可出兵但不向平台履约。</summary>
        public void DeliverLiveGift(string sourceRoom, string eventId, string nickname, string giftId, int count,
            GiftTroopSpawnData spawn, Action<GameGiftConfig, Func<bool>, Action<bool>> create)
        {
            var identity = _liveIdentity;
            if (!IsCurrentGift(identity?.RoomId) || string.IsNullOrWhiteSpace(eventId)) return;
            var rule = int.TryParse(giftId, out int id) ? Client.FindGift(id) : null;
            bool completed = false;
            // 断线保留同场等待队列，换场或终止后不再生成旧场士兵。
            bool Current() => ReferenceEquals(identity, _liveIdentity) && IsCurrentGift(identity.RoomId);
            // 主播只能确认本房间的礼物。
            void Finish(bool success)
            {
                if (completed || !ReferenceEquals(identity, _liveIdentity) || !IsCurrentGift(sourceRoom)) return;
                completed = true;
                if (success) ConfirmGift(sourceRoom, eventId, nickname, rule.DisplayId.ToString(), count);
                else GiftRejected?.Invoke(eventId);
            }
            try
            {
                if (!GameConfigValidator.MatchesDelivery(rule, count, spawn) || ValidateGiftAssets?.Invoke(rule) != true)
                    Finish(false);
                else if (spawn == null) Finish(true);
                else create(rule, Current, Finish);
            }
            catch (Exception error)
            {
                Finish(false);
                Debug.LogException(error);
            }
        }

        /// <summary>平台完成必需消息类型的订阅后开放操作。重绑必须重新确认。</summary>
        public void SetPlatformReady(bool ready)
        {
            _platformReadySession = ready && ReadyForPlatformPush ? LastStartResult : null;
        }

        /// <summary>初始化网络服务。Windows 正式入口禁用测试身份、自动匹配、调试面板和详细协议日志。</summary>
        private void Awake()
        {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
            testMode = connectOnStart = autoMatchAfterBind = false;
            showLiveTestPanel = showEquipmentGmPanel = showRuntimeLogPanel = false;
            logPkProtocolDetails = logPlayerProtocolDetails = logEquipmentProtocolDetails = false;
            if (Instance != null && Instance != this)
            {
                enabled = false;
                return;
            }
#endif
            Instance = this;
            _mainThread = new MainThreadDispatcher();
            Client = new NetworkClient(network, _mainThread);
            Client.Error += exception => Debug.LogException(exception);
            Client.TransportStateChanged +=
                state => Debug.Log($"[Net][State] Transport: {state}");
            Client.GameConfigLoaded += version =>
            {
                // 开推许可之前的恢复快照已经过主线程。分帧派发时不能只看接收线程的就绪标志。
                _dispatchedConfiguration = LastStartResult;
                Debug.Log($"[Net] 游戏配置已校验，版本 {version}。");
            };
            Client.Bind.BindCompleted += response =>
            {
                if (response.Accepted && ReferenceEquals(LastStartResult?.Bind, response))
                    PlayerCampsRestored?.Invoke(response);
            };
            Client.SessionTerminated += result =>
            {
                SetPlatformReady(false);
                GetComponent<PkMatchBanner>()?.Clear();
                Debug.LogWarning($"[Net][Session] {result.TerminationMessage} ({result.Reason})");
                SessionTerminated?.Invoke(result);
            };
            if (testMode)
            {
                Client.PacketSent += packet => LogPacket("C->S", packet);
                Client.PacketReceived += packet => LogPacket("S->C", packet);
            }
            Client.Pk.StartResponseReceived += OnPkStartResponse;
            Client.Pk.BattleStarted += OnPkBattleStarted;
            Client.Pk.BattleSnapshotRefreshed += snapshot => PkBattleSnapshotRefreshed?.Invoke(snapshot);
            Client.Pk.NoActiveSession += () => NoActivePkSession?.Invoke();
            Client.Pk.BattleEnded += OnPkBattleEnded;
            Client.Pk.SyncCommandReceived += OnPkSyncCommand;
            Client.Pk.TroopsAwaitingRecovery += command =>
            {
                if (Platform.LivePlatform.Required && IsCurrentGift(_liveIdentity?.RoomId))
                    EnqueueWaitingGift(null, command);
            };
            Client.Pk.CommandAcknowledged += ack =>
            {
                if (logPkProtocolDetails || !ack.Accepted)
                    Debug.Log($"[Net][PK] 命令确认 局号={ack.SessionId} 事件={ack.EventId} 接收={ack.Accepted} 重复={ack.Duplicate} 原因={ack.ErrorCode}");
            };
            Client.Player.PlayerEntered += OnPlayerEntered;
            Client.Player.PlayerLeft += OnPlayerLeft;
            Client.Player.PlayerCampSelected += OnPlayerCampSelected;
            Client.Player.GiftReceived += OnPlayerGifted;
            Client.LiveTest.ResponseReceived += OnLiveTestResponse;
            Client.Equipment.QueryResponseReceived += OnEquipmentQueryResponse;
            Client.Equipment.CreateResponseReceived += OnEquipmentCreateResponse;
            Client.Equipment.UpgradeResponseReceived += OnEquipmentUpgradeResponse;
            Client.Equipment.EquipResponseReceived += OnEquipmentEquipResponse;
            Client.Equipment.UnequipResponseReceived += OnEquipmentUnequipResponse;
            Client.Equipment.Changed += OnEquipmentChanged;

            if (testMode && showRuntimeLogPanel &&
                GetComponent<RuntimeLogPanel>() == null)
            {
                gameObject.AddComponent<RuntimeLogPanel>();
            }

            if (testMode && showLiveTestPanel)
            {
                LiveTestPanel panel = GetComponent<LiveTestPanel>();
                if (panel == null)
                    panel = gameObject.AddComponent<LiveTestPanel>();
                panel.Initialize(this);
            }

            if (testMode && showEquipmentGmPanel)
            {
                EquipmentGmPanel panel = GetComponent<EquipmentGmPanel>();
                if (panel == null)
                    panel = gameObject.AddComponent<EquipmentGmPanel>();
                panel.Initialize(this);
            }

            if (showPkMatchBanner)
            {
                PkMatchBanner banner = GetComponent<PkMatchBanner>();
                if (banner == null)
                    banner = gameObject.AddComponent<PkMatchBanner>();
                banner.Initialize(this);
            }
        }

        private async void Start()
        {
            if (connectOnStart)
                await StartConfiguredSessionAsync();
        }

        /// <summary>网络事件始终照常分发。场景恢复后按新快照核对暂存的礼物，不阻塞撤权和换房。</summary>
        private void Update()
        {
            _mainThread?.Drain();
            if (_waitingForAdapter.Count == 0) return;
            if (_sessionLifetime.IsCancellationRequested || LastStartResult?.TerminationMessage != null)
            {
                _waitingForAdapter.Clear();
                return;
            }
            var binding = LastStartResult;
            if (!ReadyForPlatformPush || !GiftAdapterAttached || !ReferenceEquals(_validatedGifts, binding) ||
                !ReferenceEquals(_dispatchedConfiguration, binding))
                return;
            // 正式连接的开推许可已经覆盖查局屏障。主服关闭 PK 时不会另发无局通知。
            var current = Client.Pk.CurrentSession;
            // 断线会先撤销许可、再清空快照。两次读取之间若发生断线，保留队列等下一次查局。
            if (!ReadyForPlatformPush || !ReferenceEquals(binding, LastStartResult)) return;
            // 和主线程网络派发采用相同的单帧上限，避免一次处理完整的断线积压。
            int remaining = Math.Min(_waitingForAdapter.Count, 256);
            while (remaining-- > 0 && GiftAdapterAttached && _waitingForAdapter.Count > 0)
            {
                if (Client.Player.LocalRounds.WaitingForBattle(_waitingForAdapter.Peek().Receipt)) break;
                var (local, pk, receipt) = _waitingForAdapter.Dequeue();
                if (local != null)
                {
                    if (current?.Status != PKSessionStatus.Running) DispatchLocalGift(local, receipt, true);
                    else if (RememberLocalGift(local.EventId))
                        GiftRejected?.Invoke(local.EventId);
                }
                else if (current?.Status == PKSessionStatus.Running && current.SessionId == pk.SessionId)
                    OnPkSyncCommand(pk);
            }
            _adapterOverflow = false;
        }

        /// <summary>适配器暂时卸载时先保留原事件，恢复后再由普通场或当前 PK 局去重。禁止跨场补发。</summary>
        private bool WaitForGiftAdapter(LivePlayerGiftNotify local, SyncCommand pk,
            LocalGiftRounds.Receipt receipt = default)
        {
            // 同场重绑时普通礼物可能早于无局通知，先保留到查局许可到达，不提前占去重编号。
            if (!Platform.LivePlatform.Required || (GiftAdapterAttached && (pk is { DeliveryOnly: false } ||
                (ReadyForPlatformPush && ReferenceEquals(_dispatchedConfiguration, LastStartResult)))))
                return false;
            EnqueueWaitingGift(local, pk, receipt);
            return true;
        }

        private void EnqueueWaitingGift(LivePlayerGiftNotify local, SyncCommand pk,
            LocalGiftRounds.Receipt receipt = default)
        {
            if (_waitingForAdapter.Count >= AdapterGiftLimit)
            {
                if (!_adapterOverflow) Debug.LogError("[DY] 战斗适配器暂存队列已满，请核对未交付的礼物。");
                _adapterOverflow = true;
                return;
            }
            if (pk != null && !pk.DeliveryOnly) pk = PkService.TroopsOnly(pk);
            _waitingForAdapter.Enqueue((local, pk, receipt));
        }

        public Task<AnchorSessionStartResult> StartConfiguredSessionAsync()
        {
            if (!testMode)
            {
                throw new InvalidOperationException(
                    "TestMode is disabled. Pass AnchorId and RoomId from the DY integration " +
                    "to StartAnchorSessionAsync.");
            }

            return StartTestSessionAsync();
        }

        public Task<AnchorSessionStartResult> StartTestSessionAsync()
        {
            if (!testMode)
                throw new InvalidOperationException("正式会话不允许使用测试身份。");
            string path = ResolveTestIdentityPath();
            if (!File.Exists(path))
            {
                DyTestIdentityStore.WriteTemplate(path);
                throw new FileNotFoundException(
                    $"Created DY test identity template. Fill AnchorId and RoomId, then retry: {path}",
                    path);
            }

            DyAnchorIdentity identity = DyTestIdentityStore.Load(path);
            return StartAnchorSessionAsync(
                identity.AnchorId,
                identity.AnchorName,
                identity.RoomId);
        }

        public Task<AnchorSessionStartResult> StartAnchorSessionAsync(
            string anchorId,
            string roomId)
        {
            return StartAnchorSessionAsync(anchorId, anchorId, roomId);
        }

        public Task<AnchorSessionStartResult> StartAnchorSessionAsync(
            string anchorId,
            string anchorName,
            string roomId)
        {
            return StartAnchorSessionAsync(anchorId, anchorName, roomId, string.Empty);
        }

        /// <summary>使用已核验的本场身份和短期票据登录。</summary>
        public Task<AnchorSessionStartResult> StartAnchorSessionAsync(
            string anchorId, string anchorName, string roomId, string authTicket) =>
            StartAnchorSessionAsync(anchorId, anchorName, roomId, authTicket, CancellationToken.None);

        /// <summary>使用平台核验后的本场身份与短期票据绑定主服并等待配置。退出时可取消等待。</summary>
        public async Task<AnchorSessionStartResult> StartAnchorSessionAsync(
            string anchorId,
            string anchorName,
            string roomId,
            string authTicket,
            CancellationToken cancellationToken,
            string platform = null)
        {
            if (!testMode && (string.IsNullOrWhiteSpace(authTicket) ||
                network.TransportMode != NetworkTransportMode.WebSocket ||
                !Uri.TryCreate(WebSocketUrl, UriKind.Absolute, out Uri endpoint) ||
                endpoint.Scheme != "wss" || endpoint.UserInfo.Length != 0))
                throw new InvalidOperationException("正式登录需要有效的游戏票据和安全的 WSS 地址。");
            SetPlatformReady(false);
            try
            {
                var bind = new BindOptions
                {
                    AnchorId = anchorId,
                    AnchorName = string.IsNullOrWhiteSpace(anchorName) ? anchorId : anchorName,
                    RoomId = roomId,
                    AuthTicket = authTicket
                };
                if (platform != null)
                    bind.Platform = platform;

                Debug.Log("[Net] 正在连接并绑定主播。");
                BeginGiftScope(bind, cancellationToken);
                AnchorSessionStartResult result = await Client.ConnectAndConfigureAsync(bind, cancellationToken);
                if (result.TerminationMessage != null)
                    return result;
                if (!result.Success)
                {
                    Debug.LogWarning($"[Net] 主播绑定失败，原因 {result.Reason}。");
                }
                else if (ReadyForPlatformPush && ReferenceEquals(result, LastStartResult))
                {
                    Debug.Log("[Net] 主播绑定成功，心跳已启动。");

                    if (testMode && autoMatchAfterBind)
                        await RegisterPkMatchAsync();
                }

                return result;
            }
            catch (Exception ex) when (testMode && !(ex is OperationCanceledException))
            {
                Debug.LogException(ex);
                throw;
            }
        }

        public void SaveTestIdentity(string anchorId, string roomId)
        {
            SaveTestIdentity(anchorId, anchorId, roomId);
        }

        public void SaveTestIdentity(string anchorId, string anchorName, string roomId)
        {
            DyTestIdentityStore.Save(
                ResolveTestIdentityPath(),
                new DyAnchorIdentity(anchorId, anchorName, roomId));
        }

        public Task StopClientAsync()
        {
            SetPlatformReady(false);
            Debug.Log("[Net][Flow] Stopping network client.");
            GetComponent<PkMatchBanner>()?.Clear();
            return Client == null ? Task.CompletedTask : Client.StopAsync();
        }

        /// <summary>在运行期平滑切换底层连接通道（WSS 公网或原生 TCP），可选在测试模式下自动按新通道重新连接并绑定主播。</summary>
        public async Task<AnchorSessionStartResult> SwitchTransportModeAsync(
            NetworkTransportMode mode,
            bool reconnectTestSession = false)
        {
            GetComponent<PkMatchBanner>()?.Clear();
            if (Client != null)
            {
                await Client.SwitchTransportModeAsync(mode);
            }
            else
            {
                network.TransportMode = mode;
                network.Validate();
            }

            Debug.Log($"[Net][Flow] 传输模式已切换为 {mode} ({network.GetEndpointSummary()})");
            if (reconnectTestSession && testMode)
                return await StartTestSessionAsync();

            return null;
        }

        public async Task<AnchorSessionStartResult> ReconnectTestSessionAsync()
        {
            if (!testMode)
                throw new InvalidOperationException("ReconnectTestSessionAsync requires TestMode.");

            Debug.Log("[Net][Flow] Reconnecting and rebinding the configured anchor session.");
            await StopClientAsync();
            return await StartTestSessionAsync();
        }

        public Task<long> RegisterPkMatchAsync()
        {
            EnsurePkReady();
            long durationMs = ResolvePkDurationMs();
            LogPkDetail("C->S", $"Registering match. Duration={durationMs}ms");
            return Client.Pk.RegisterMatchAsync(durationMs);
        }

        public Task<long> CancelPkMatchAsync(string reason = "cancelled")
        {
            EnsurePkReady();
            LogPkDetail("C->S", $"Cancelling match. Reason={reason}");
            return Client.Pk.CancelMatchAsync(reason);
        }

        public Task<long> StartPkWithRoomAsync(string targetRoomId)
        {
            EnsurePkReady();
            long durationMs = ResolvePkDurationMs();
            LogPkDetail(
                "C->S",
                $"Starting with room. TargetRoomId={targetRoomId}, " +
                $"Duration={durationMs}ms");
            return Client.Pk.StartDirectAsync(targetRoomId, durationMs);
        }

        private void OnPkStartResponse(PKStartClientResponse response)
        {
            string sessionId = response.Snapshot?.SessionId ?? string.Empty;
            LogPkDetail(
                "S->C",
                $"Start response. Accepted={response.Accepted}, " +
                $"Reason={response.Reason}, SessionId={sessionId}");
        }

        private void OnPkBattleStarted(SessionSnapshot snapshot)
        {
            Debug.Log(
                $"[Net][Flow] PK battle started. SessionId={snapshot.SessionId}, " +
                $"RoomA={snapshot.AnchorA?.RoomId}, RoomB={snapshot.AnchorB?.RoomId}, " +
                $"Score={snapshot.ScoreA}:{snapshot.ScoreB}");
            PkBattleStarted?.Invoke(snapshot);
        }

        private void OnPkBattleEnded(SubmitGiftResponse response)
        {
            Debug.Log(
                $"[Net][Flow] PK end response. Accepted={response.Accepted}, " +
                $"Reason={response.Reason}, SessionId={response.SessionId}");
            PkBattleEnded?.Invoke(response);
        }

        /// <summary>同场换票保留已排队的礼物。新场次先切换接收身份，在队尾放入标记隔开旧消息。</summary>
        private void BeginGiftScope(BindOptions bind, CancellationToken lifetime)
        {
            AnchorSessionStartResult last = LastStartResult;
            if (_liveIdentity == null || lifetime != _sessionLifetime || last?.TerminationMessage != null ||
                bind.AnchorId != _liveIdentity.AnchorId || bind.RoomId != _liveIdentity.RoomId ||
                bind.Platform != _liveIdentity.Platform)
            {
                Client.Player.LocalRounds.Reset();
                _sessionLifetime = lifetime;
                _previousBinding = null;
                _localGiftIds.Clear();
                _localGiftOrder.Clear();
                _waitingForAdapter.Clear();
                _adapterOverflow = false;
                _validatedGifts = null;
                // 队列中只保存主播和房间标识，不能引用持有登录票据的原对象。
                var identity = new BindOptions
                {
                    AnchorId = bind.AnchorId, RoomId = bind.RoomId, Platform = bind.Platform
                };
                _liveIdentity = identity;
                _mainThread.Post(() => _dispatchedIdentity = identity);
            }
            else if (last?.Success == true)
            {
                // 新连接处于 Connecting 时 LastStartResult 会被清空，此时仍可处理旧连接已收到的确认。
                _previousBinding = last;
            }
        }

        /// <summary>撤权、换场、换房后排队中的旧礼物不可用于出兵或履约。</summary>
        private bool IsCurrentGift(string roomId) =>
            ReferenceEquals(_liveIdentity, _dispatchedIdentity) &&
            CanConfirmGift(_dispatchedIdentity, LastStartResult, _sessionLifetime, roomId, _previousBinding);

        /// <summary>对局同步包含双方礼物。先校验本端的会话，履约时再核对送礼来源房间。</summary>
        private void OnPkSyncCommand(SyncCommand command)
        {
            if (command?.Gift != null && (!IsCurrentGift(_liveIdentity?.RoomId) || WaitForGiftAdapter(null, command)))
                return;
            if (logPkProtocolDetails &&
                command?.PayloadCase == SyncCommand.PayloadOneofCase.Gift)
            {
                var gift = command.Gift;
                Debug.Log(
                    $"[Net][S->C][PK][Gift] EventId={command.EventId}, " +
                    $"Sequence={command.Sequence}, SourceSide={gift.SourceSide}, " +
                    $"SourceRoomId={gift.SourceRoomId}, PlayerId={gift.PlayerId}, " +
                    $"GiftId={gift.GiftId}, GiftCount={gift.GiftCount}, " +
                    $"GiftValue={gift.GiftValue}, ScoreDelta={gift.AddScore}, " +
                    $"Score={gift.ScoreA}:{gift.ScoreB}, " +
                    $"TroopSpawns={gift.TroopSpawns.Count}, " +
                    $"BuffChanges={gift.BuffChanges.Count}");

                foreach (var change in gift.BuffChanges)
                    LogCampBuffChange(command.EventId, change);

                if (gift.TroopSpawns.Count == 0)
                {
                    Debug.Log(
                        $"[Net][S->C][PK][Gift] No troop spawn. " +
                        $"EventId={command.EventId}, GiftId={gift.GiftId}");
                }
                else
                {
                    foreach (var spawn in gift.TroopSpawns)
                    {
                        Debug.Log(
                            $"[Net][S->C][PK][TroopSpawn] EventId={command.EventId}, " +
                            $"SourceSide={gift.SourceSide}, PlayerId={gift.PlayerId}, " +
                            $"TroopId={spawn.TroopId}, TroopLevel={spawn.TroopLevel}, " +
                            $"TroopCount={spawn.TroopCount}");
                    }
                }
            }
            else if (logPkProtocolDetails &&
                     command?.PayloadCase == SyncCommand.PayloadOneofCase.CampBuffChanged)
            {
                foreach (var change in command.CampBuffChanged.Changes)
                    LogCampBuffChange(command.EventId, change);
            }
            else if (command?.End != null)
            {
                EndSyncPayload end = command.End;
                string reason = end.Reason switch
                {
                    "disconnect_forfeit" => "单方掉线超时判负",
                    "both_disconnected" => "双方掉线超时，按比分结算",
                    _ => end.Reason
                };
                Debug.Log($"[Net][Flow] PK 结束 局号={command.SessionId} 胜方={end.WinnerSide} " +
                    $"比分={end.ScoreA}:{end.ScoreB} 原因={reason}");
            }
            PkSyncReceived?.Invoke(command);
            if (!Platform.LivePlatform.Required && command?.Gift != null)
            {
                GiftSyncPayload gift = command.Gift;
                ConfirmGift(gift.SourceRoomId, command.EventId, gift.ViewerName, gift.GiftId, gift.GiftCount);
            }
        }

        /// <summary>PK 双方均收到出兵同步，只有送礼观众所在直播间负责向平台履约。</summary>
        private void ConfirmGift(string roomId, string eventId, string nickname, string giftId, int count)
        {
            if (string.IsNullOrWhiteSpace(eventId) || count <= 0 || !IsCurrentGift(roomId))
                return;
            GiftConfirmed?.Invoke(eventId, nickname, giftId, count);
        }

        /// <summary>重绑与已入队礼物共用临时错误清单。未识别的拒绝不能沿用旧身份。</summary>
        public static bool CanRetryBind(string reason) =>
            reason is "auth_ticket_expired" or "room_closing" or "anchor_bind_failed" or "server_unavailable";

        /// <summary>同场断线、换票及临时拒绝保留已入队礼物。换房、撤权、顶号后禁止使用旧身份履约。</summary>
        public static bool CanConfirmGift(BindOptions identity, AnchorSessionStartResult session,
            CancellationToken lifetime, string sourceRoomId, AnchorSessionStartResult previousBinding = null)
        {
            if (session == null || (!session.Success && CanRetryBind(session.Reason)))
                session = previousBinding;
            if (lifetime.IsCancellationRequested || identity == null || session?.Success != true ||
                string.IsNullOrWhiteSpace(sourceRoomId))
                return false;

            ClientBindResponse bound = session.Bind;
            return sourceRoomId == bound.RoomId && identity.RoomId == bound.RoomId &&
                   identity.AnchorId == bound.AnchorId && identity.Platform == bound.Platform;
        }

        private static void LogCampBuffChange(string eventId, CampBuffChange change)
        {
            CampBuffState buff = change?.Buff;
            Debug.Log(
                $"[Net][S->C][PK][CampBuff] EventId={eventId}, " +
                $"Change={change?.ChangeType}, Reason={change?.Reason}, " +
                $"InstanceId={buff?.InstanceId}, BuffId={buff?.BuffId}, " +
                $"Name={buff?.BuffName}, Level={buff?.BuffLevel}, " +
                $"TargetSide={buff?.TargetSide}, SourceSide={buff?.SourceSide}, " +
                $"PlayerId={buff?.SourcePlayerId}, Stacks={buff?.StackCount}, Duration={buff?.DurationMs}, " +
                $"Start={buff?.StartTimeMs}, Expire={buff?.ExpireTimeMs}, " +
                $"Version={buff?.Version}, Effect={buff?.EffectType}:{buff?.EffectValue}");
        }

        public Task<long> TestPlayerEnterAsync(
            string openId,
            string nickname,
            string avatar = "")
        {
            return SendLiveTestAsync(new LiveClientTestRequest
            {
                Action = LiveClientTestAction.Enter,
                OpenId = openId ?? string.Empty,
                Nickname = nickname ?? string.Empty,
                Avatar = avatar ?? string.Empty
            });
        }

        public Task<long> TestPlayerSelectCampAsync(
            string openId,
            string nickname,
            int camp)
        {
            if (camp is not (1 or 2))
                throw new ArgumentOutOfRangeException(nameof(camp), "Camp must be 1 or 2.");

            return SendLiveTestAsync(new LiveClientTestRequest
            {
                Action = LiveClientTestAction.SelectCamp,
                OpenId = openId ?? string.Empty,
                Nickname = nickname ?? string.Empty,
                Camp = camp == 1 ? LivePlayerCamp.Red : LivePlayerCamp.Blue
            });
        }

        public Task<long> TestPlayerGiftAsync(
            string openId,
            string nickname,
            string giftId,
            int giftCount = 1,
            int giftValue = 10)
        {
            return SendLiveTestAsync(new LiveClientTestRequest
            {
                Action = LiveClientTestAction.Gift,
                OpenId = openId ?? string.Empty,
                Nickname = nickname ?? string.Empty,
                GiftId = giftId ?? string.Empty,
                GiftCount = giftCount,
                GiftValue = giftValue
            });
        }

        public Task<long> GmQueryEquipmentAsync(ulong playerId)
        {
            EnsureEquipmentGmReady();
            Debug.Log($"[Net][C->S][Equipment] Query PlayerId={playerId}");
            return Client.Equipment.QueryAsync(playerId);
        }

        public Task<long> GmCreateEquipmentAsync(ulong playerId, uint equipmentId)
        {
            EnsureEquipmentGmReady();
            string operationId = CreateOperationId();
            Debug.Log(
                $"[Net][C->S][Equipment] Create PlayerId={playerId}, " +
                $"EquipmentId={equipmentId}, OperationId={operationId}");
            return Client.Equipment.CreateAsync(operationId, playerId, equipmentId);
        }

        public Task<long> GmUpgradeEquipmentAsync(ulong playerId, ulong equipmentUid)
        {
            EnsureEquipmentGmReady();
            string operationId = CreateOperationId();
            Debug.Log(
                $"[Net][C->S][Equipment] Upgrade PlayerId={playerId}, " +
                $"EquipmentUid={equipmentUid}, OperationId={operationId}");
            return Client.Equipment.UpgradeAsync(
                operationId,
                playerId,
                equipmentUid);
        }

        public Task<long> GmEquipEquipmentAsync(
            ulong playerId,
            ulong equipmentUid,
            uint targetSlot)
        {
            EnsureEquipmentGmReady();
            string operationId = CreateOperationId();
            Debug.Log(
                $"[Net][C->S][Equipment] Equip PlayerId={playerId}, " +
                $"EquipmentUid={equipmentUid}, TargetSlot={targetSlot}, " +
                $"OperationId={operationId}");
            return Client.Equipment.EquipAsync(
                operationId,
                playerId,
                equipmentUid,
                targetSlot);
        }

        public Task<long> GmUnequipEquipmentAsync(ulong playerId, ulong equipmentUid)
        {
            EnsureEquipmentGmReady();
            string operationId = CreateOperationId();
            Debug.Log(
                $"[Net][C->S][Equipment] Unequip PlayerId={playerId}, " +
                $"EquipmentUid={equipmentUid}, OperationId={operationId}");
            return Client.Equipment.UnequipAsync(
                operationId,
                playerId,
                equipmentUid);
        }

        private void OnPlayerEntered(LivePlayerEnterNotify notify)
        {
            if (logPlayerProtocolDetails)
            {
                var troopModule = notify.Modules?.Troop;
                var troopText = troopModule == null
                    ? "TroopModule=None"
                    : $"TroopSchema={troopModule.SchemaVersion}, " +
                      $"TroopTypes={troopModule.Troops.Count}";
                Debug.Log(
                    $"[Net][S->C][Player] Enter RoomId={notify.RoomId}, " +
                    $"PlayerId={notify.Player?.PlayerId}, " +
                    $"Nickname={notify.Player?.Nickname}, FirstEnter={notify.FirstEnter}, " +
                    $"{troopText}, Payload={notify}");
            }
            PlayerEntered?.Invoke(notify);
        }

        private void OnPlayerLeft(LivePlayerLeaveNotify notify)
        {
            if (logPlayerProtocolDetails)
            {
                Debug.Log(
                    $"[Net][S->C][Player] Leave RoomId={notify.RoomId}, " +
                    $"PlayerId={notify.PlayerId}, Reason={notify.Reason}, Payload={notify}");
            }
            PlayerLeft?.Invoke(notify);
        }

        private void OnPlayerCampSelected(LivePlayerCampSelectedNotify notify)
        {
            if (logPlayerProtocolDetails)
            {
                Debug.Log(
                    $"[Net][S->C][Player] CampSelected RoomId={notify.RoomId}, " +
                    $"PlayerId={notify.PlayerId}, Camp={notify.Camp}({(int)notify.Camp}), " +
                    $"Previous={notify.PreviousCamp}({(int)notify.PreviousCamp}), " +
                    $"Changed={notify.Changed}, Payload={notify}");
            }
            PlayerCampSelected?.Invoke(notify);
        }

        /// <summary>已交付或已明确过期的普通场出兵按原事件号去重。临时等待时不提前占用编号。</summary>
        private bool RememberLocalGift(string eventId)
        {
            if (string.IsNullOrWhiteSpace(eventId)) return true;
            if (!_localGiftIds.Add(eventId)) return false;
            _localGiftOrder.Enqueue(eventId);
            if (_localGiftOrder.Count > 16384)
                _localGiftIds.Remove(_localGiftOrder.Dequeue());
            return true;
        }

        private void OnPlayerGifted(LivePlayerGiftNotify notify, LocalGiftRounds.Receipt receipt) =>
            DispatchLocalGift(notify, receipt, false);

        private void DispatchLocalGift(LivePlayerGiftNotify notify, LocalGiftRounds.Receipt receipt, bool fromQueue)
        {
            if (!IsCurrentGift(notify.RoomId) || _localGiftIds.Contains(notify.EventId)) return;
            // 首礼可能在确认与开战帧之间到达。后续同局礼物排在它后面，确认前的包没有有效回执。
            if (Platform.LivePlatform.Required && !fromQueue && receipt.Id != null &&
                (_waitingForAdapter.Count > 0 || Client.Player.LocalRounds.WaitingForBattle(receipt)))
            {
                EnqueueWaitingGift(notify, null, receipt);
                return;
            }
            if (Platform.LivePlatform.Required && !Client.Player.LocalRounds.CanDeliver(receipt))
            {
                RememberLocalGift(notify.EventId);
                GiftRejected?.Invoke(notify.EventId);
                return;
            }
            if (WaitForGiftAdapter(notify, null, receipt) || !RememberLocalGift(notify.EventId)) return;
            if (logPlayerProtocolDetails)
            {
                Debug.Log(
                    $"[Net][S->C][Gift] RoomId={notify.RoomId}, " +
                    $"PlayerId={notify.PlayerId}, GiftId={notify.GiftId}, " +
                    $"Count={notify.GiftCount}, Value={notify.GiftValue}, " +
                    $"EventId={notify.EventId}, Payload={notify}");

                var troopSpawn = notify.TroopSpawn;
                if (troopSpawn == null)
                {
                    Debug.Log(
                        $"[Net][S->C][Gift] No troop spawn. RoomId={notify.RoomId}, " +
                        $"PlayerId={notify.PlayerId}, GiftId={notify.GiftId}, " +
                        $"EventId={notify.EventId}");
                }
                else
                {
                    Debug.Log(
                        $"[Net][S->C][TroopSpawn] RoomId={notify.RoomId}, " +
                        $"PlayerId={notify.PlayerId}, TroopId={troopSpawn.TroopId}, " +
                        $"TroopLevel={troopSpawn.TroopLevel}, " +
                        $"TroopCount={troopSpawn.TroopCount}, EventId={notify.EventId}");
                }
            }
            PlayerGifted?.Invoke(notify, receipt);
            if (!Platform.LivePlatform.Required)
                ConfirmGift(notify.RoomId, notify.EventId, string.Empty, notify.GiftId, notify.GiftCount);
        }

        private void OnLiveTestResponse(LiveClientTestResponse response)
        {
            Debug.Log(
                $"[Net][S->C][LiveTest] Action={response.Action}, " +
                $"Accepted={response.Accepted}, Reason={response.Reason}, " +
                $"EventId={response.EventId}, Payload={response}");
            LiveTestResponseReceived?.Invoke(response);
        }

        private void OnEquipmentQueryResponse(S2CEquipmentQueryResponse response)
        {
            LogEquipmentDetail(
                $"Query Accepted={response.Accepted}, Reason={response.Reason}, " +
                $"PlayerId={response.PlayerId}, Version={response.ModuleVersion}, " +
                $"Payload={response}");
            EquipmentQueryResponseReceived?.Invoke(response);
        }

        private void OnEquipmentCreateResponse(S2CEquipmentCreateResponse response)
        {
            LogEquipmentDetail(
                $"Create Accepted={response.Accepted}, Reason={response.Reason}, " +
                $"PlayerId={response.PlayerId}, Version={response.ModuleVersion}, " +
                $"OperationId={response.OperationId}, Payload={response}");
            EquipmentCreateResponseReceived?.Invoke(response);
        }

        private void OnEquipmentUpgradeResponse(S2CEquipmentUpgradeResponse response)
        {
            LogEquipmentDetail(
                $"Upgrade Accepted={response.Accepted}, Reason={response.Reason}, " +
                $"PlayerId={response.PlayerId}, Version={response.ModuleVersion}, " +
                $"OperationId={response.OperationId}, Payload={response}");
            EquipmentUpgradeResponseReceived?.Invoke(response);
        }

        private void OnEquipmentEquipResponse(S2CEquipmentEquipResponse response)
        {
            LogEquipmentDetail(
                $"Equip Accepted={response.Accepted}, Reason={response.Reason}, " +
                $"PlayerId={response.PlayerId}, Version={response.ModuleVersion}, " +
                $"OperationId={response.OperationId}, Payload={response}");
            EquipmentEquipResponseReceived?.Invoke(response);
        }

        private void OnEquipmentUnequipResponse(S2CEquipmentUnequipResponse response)
        {
            LogEquipmentDetail(
                $"Unequip Accepted={response.Accepted}, Reason={response.Reason}, " +
                $"PlayerId={response.PlayerId}, Version={response.ModuleVersion}, " +
                $"OperationId={response.OperationId}, Payload={response}");
            EquipmentUnequipResponseReceived?.Invoke(response);
        }

        private void OnEquipmentChanged(S2CEquipmentChangedNotify notify)
        {
            LogEquipmentDetail(
                $"Changed Type={notify.ChangeType}, PlayerId={notify.PlayerId}, " +
                $"Version={notify.ModuleVersion}, OperationId={notify.OperationId}, " +
                $"Reason={notify.Reason}, Payload={notify}");
            EquipmentChanged?.Invoke(notify);
        }

        private Task<long> SendLiveTestAsync(LiveClientTestRequest request)
        {
            if (!testMode)
                throw new InvalidOperationException("Live test actions require TestMode.");
            if (!IsAnchorSessionReady)
                throw new InvalidOperationException("主播未连接，请先点击“主播重新连接”。");
            if (string.IsNullOrWhiteSpace(request.OpenId))
                throw new ArgumentException("OpenId is required.", nameof(request));

            Debug.Log(
                $"[Net][C->S][LiveTest] Action={request.Action}, OpenId={request.OpenId}, " +
                $"Camp={request.Camp}, GiftId={request.GiftId}, Count={request.GiftCount}");
            return Client.LiveTest.SendAsync(request);
        }

        private void EnsurePkReady()
        {
            if (Client == null)
                throw new InvalidOperationException("Network client is not initialized.");
            if (!IsAnchorSessionReady)
                throw new InvalidOperationException("主播绑定、配置校验和互动推送就绪后才能操作 PK。");
        }

        private void EnsureEquipmentGmReady()
        {
            if (!testMode)
                throw new InvalidOperationException("Equipment GM operations require TestMode.");
            if (Client == null)
                throw new InvalidOperationException("Network client is not initialized.");
            if (!IsAnchorSessionReady)
            {
                throw new InvalidOperationException(
                    "Bind the anchor session before using equipment GM operations.");
            }
        }

        private void LogEquipmentDetail(string message)
        {
            if (logEquipmentProtocolDetails)
                Debug.Log($"[Net][S->C][Equipment] {message}");
        }

        private static string CreateOperationId()
        {
            return Guid.NewGuid().ToString("N");
        }

        private long ResolvePkDurationMs()
        {
            if (defaultPkDurationSeconds <= 0)
                throw new InvalidOperationException("Default PK duration must be greater than zero.");

            return checked((long)defaultPkDurationSeconds * 1000L);
        }

        private void LogPacket(string direction, NetPacket packet)
        {
            Debug.Log(
                $"[Net][{direction}] " +
                $"Request={packet.RequestCode}({(int)packet.RequestCode}), " +
                $"Action={packet.ActionCode}({(int)packet.ActionCode}), " +
                $"MsgId={packet.MessageId}, Body={packet.Body.Length}B");

            if (!logPkProtocolDetails || !IsPkPacket(packet))
                return;

            try
            {
                IMessage message = ParsePkMessage(packet, out string operation);
                Debug.Log(
                    $"[Net][{direction}][PK] Operation={operation}, " +
                    $"Request={packet.RequestCode}({(int)packet.RequestCode}), " +
                    $"Action={packet.ActionCode}({(int)packet.ActionCode}), " +
                    $"MsgId={packet.MessageId}, Type={message.Descriptor.Name}, " +
                    $"Payload={message}");
            }
            catch (Exception ex)
            {
                Debug.LogWarning(
                    $"[Net][{direction}][PK] Failed to parse packet. " +
                    $"Request={packet.RequestCode}({(int)packet.RequestCode}), " +
                    $"Action={packet.ActionCode}({(int)packet.ActionCode}), " +
                    $"MsgId={packet.MessageId}, Body={packet.Body.Length}B, Error={ex.Message}");
            }
        }

        private void LogPkDetail(string direction, string message)
        {
            if (logPkProtocolDetails)
                Debug.Log($"[Net][{direction}][PK] {message}");
        }

        private static bool IsPkPacket(NetPacket packet)
        {
            return packet.RequestCode == RequestCode.C2SPkSession ||
                   packet.RequestCode == RequestCode.S2CPkStart ||
                   packet.RequestCode == RequestCode.S2CPkEnd ||
                   packet.RequestCode == RequestCode.S2CPkSync;
        }

        private static IMessage ParsePkMessage(NetPacket packet, out string operation)
        {
            switch (packet.RequestCode)
            {
                case RequestCode.C2SPkSession when packet.ActionCode == ActionCode.Match:
                    operation = "RegisterMatch";
                    return PKMatchmakingRegisterRequest.Parser.ParseFrom(packet.Body);

                case RequestCode.C2SPkSession when packet.ActionCode == ActionCode.Four:
                    operation = "CancelMatch";
                    return PKMatchmakingCancelRequest.Parser.ParseFrom(packet.Body);

                case RequestCode.C2SPkSession when packet.ActionCode == ActionCode.One:
                    operation = "StartDirect";
                    return PKStartClientRequest.Parser.ParseFrom(packet.Body);

                case RequestCode.S2CPkStart:
                    operation = "StartResponse";
                    return PKStartClientResponse.Parser.ParseFrom(packet.Body);

                case RequestCode.S2CPkEnd:
                    operation = "EndResponse";
                    return SubmitGiftResponse.Parser.ParseFrom(packet.Body);

                case RequestCode.S2CPkSync:
                    operation = "Sync";
                    return SyncCommand.Parser.ParseFrom(packet.Body);

                default:
                    throw new InvalidOperationException(
                        $"Unsupported PK route: {packet.RequestCode}/{packet.ActionCode}");
            }
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
            Client?.Dispose();
            Client = null;
        }

        private string ResolveTestIdentityPath()
        {
            if (Path.IsPathRooted(testIdentityMarkdownPath))
                return Path.GetFullPath(testIdentityMarkdownPath);

#if UNITY_EDITOR || UNITY_STANDALONE_WIN
            return Path.Combine(
                Application.streamingAssetsPath,
                Path.GetFileName(testIdentityMarkdownPath));
#else
            return Path.Combine(
                Application.persistentDataPath,
                Path.GetFileName(testIdentityMarkdownPath));
#endif
        }
    }

    public sealed class PkMatchBanner : MonoBehaviour
    {
        private const float Margin = 12f;
        private const float Height = 76f;
        private const float MaxWidth = 1200f;

        private NetworkRuntime _runtime;
        private SessionSnapshot _snapshot;
        private GUIStyle _boxStyle;
        private GUIStyle _textStyle;

        public void Initialize(NetworkRuntime runtime)
        {
            if (_runtime == runtime)
                return;

            Unsubscribe();
            _runtime = runtime;
            if (_runtime == null)
                return;

            _runtime.PkBattleStarted += OnBattleStarted;
            _runtime.PkBattleSnapshotRefreshed += OnBattleStarted;
            _runtime.NoActivePkSession += Clear;
            _runtime.PkBattleEnded += OnBattleEnded;
            _runtime.PkSyncReceived += OnPkSyncReceived;
            _snapshot = _runtime.Client?.Pk.CurrentSession;
        }

        public static string Format(SessionSnapshot snapshot)
        {
            if (snapshot == null)
                return string.Empty;

            PKAnchorInfo anchorA = snapshot.AnchorA;
            PKAnchorInfo anchorB = snapshot.AnchorB;
            string nameA = ResolveAnchorName(anchorA);
            string nameB = ResolveAnchorName(anchorB);
            string roomA = anchorA?.RoomId ?? string.Empty;
            string roomB = anchorB?.RoomId ?? string.Empty;
            return $"{nameA}  VS  {nameB}\n房间A：{roomA}    房间B：{roomB}    PK：{snapshot.SessionId}";
        }

        public void Clear()
        {
            _snapshot = null;
        }

        private void OnBattleStarted(SessionSnapshot snapshot)
        {
            _snapshot = snapshot?.Clone();
        }

        private void OnBattleEnded(SubmitGiftResponse response)
        {
            if (response?.Accepted == true && _snapshot?.SessionId == response.SessionId)
                Clear();
        }

        private void OnPkSyncReceived(SyncCommand command)
        {
            // 服务端可直接下发 End，无需等待结束回包。
            if (command?.End != null && _snapshot?.SessionId == command.SessionId)
                Clear();
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }

        private void OnGUI()
        {
            string text = Format(_snapshot);
            if (string.IsNullOrEmpty(text))
                return;

            EnsureStyles();
            int previousDepth = GUI.depth;
            GUI.depth = -100;
            float width = Mathf.Min(MaxWidth, Mathf.Max(320f, Screen.width - Margin * 2f));
            var rect = new Rect((Screen.width - width) * 0.5f, Margin, width, Height);
            GUI.Box(rect, GUIContent.none, _boxStyle);
            GUI.Label(rect, text, _textStyle);
            GUI.depth = previousDepth;
        }

        private void EnsureStyles()
        {
            if (_boxStyle != null)
                return;

            _boxStyle = new GUIStyle(GUI.skin.box);
            _textStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = Mathf.Clamp(Screen.width / 55, 18, 30),
                fontStyle = FontStyle.Bold,
                normal = { textColor = Color.white }
            };
        }

        private void Unsubscribe()
        {
            if (_runtime == null)
                return;

            _runtime.PkBattleStarted -= OnBattleStarted;
            _runtime.PkBattleSnapshotRefreshed -= OnBattleStarted;
            _runtime.NoActivePkSession -= Clear;
            _runtime.PkBattleEnded -= OnBattleEnded;
            _runtime.PkSyncReceived -= OnPkSyncReceived;
            _runtime = null;
        }

        private static string ResolveAnchorName(PKAnchorInfo anchor)
        {
            if (!string.IsNullOrWhiteSpace(anchor?.AnchorName))
                return anchor.AnchorName;
            if (!string.IsNullOrWhiteSpace(anchor?.AnchorId))
                return anchor.AnchorId;
            return "未知主播";
        }
    }

    public abstract class CollapsibleRuntimePanel : MonoBehaviour
    {
        protected const float DefaultCollapsedButtonWidth = 180f;
        protected const float DefaultCollapsedButtonHeight = 48f;

        private bool _collapsed;

        protected bool DrawCollapsedState(
            Rect buttonRect,
            GUIStyle buttonStyle,
            string expandText)
        {
            if (!_collapsed)
                return false;

            if (GUI.Button(buttonRect, expandText, buttonStyle))
                _collapsed = false;

            // Restore the full window on the next OnGUI event so GUILayout
            // receives a consistent layout for the current event.
            return true;
        }

        protected void DrawCollapseButton(
            GUIStyle buttonStyle,
            float width = 90f,
            float height = 36f)
        {
            if (GUILayout.Button(
                    "收起",
                    buttonStyle,
                    GUILayout.Width(width),
                    GUILayout.Height(height)))
            {
                _collapsed = true;
            }
        }
    }

    public sealed class RuntimeLogPanel : CollapsibleRuntimePanel
    {
        private const int MaxEntries = 300;
        private const float ScreenMargin = 20f;
        private const float PreferredHeightRatio = 0.42f;
        private const float MinimumHeight = 280f;

        private readonly object _syncRoot = new object();
        private readonly List<LogEntry> _entries = new List<LogEntry>();
        private LogEntry[] _snapshot = Array.Empty<LogEntry>();
        private int _logVersion;
        private int _snapshotVersion = -1;
        private int _displayedVersion = -1;
        private bool _autoScroll = true;
        private Vector2 _scrollPosition;
        private Rect _windowRect;

        private GUIStyle _windowStyle;
        private GUIStyle _toolbarStyle;
        private GUIStyle _toolbarButtonStyle;
        private GUIStyle _logStyle;
        private GUIStyle _warningStyle;
        private GUIStyle _errorStyle;
        private GUIStyle _stackTraceStyle;

        private void Awake()
        {
            Application.logMessageReceivedThreaded += OnLogMessageReceived;
        }

        private void OnDestroy()
        {
            Application.logMessageReceivedThreaded -= OnLogMessageReceived;
        }

        private void OnGUI()
        {
            EnsureStyles();
            RefreshSnapshot();

            var collapsedButtonRect = new Rect(
                ScreenMargin,
                ScreenMargin,
                DefaultCollapsedButtonWidth,
                DefaultCollapsedButtonHeight);
            if (DrawCollapsedState(
                    collapsedButtonRect,
                    _toolbarButtonStyle,
                    $"展开日志 ({_snapshot.Length})"))
            {
                return;
            }

            float availableWidth = Mathf.Max(320f, Screen.width - ScreenMargin * 2f);
            float availableHeight = Mathf.Max(240f, Screen.height - ScreenMargin * 2f);
            float preferredHeight = Mathf.Max(
                MinimumHeight,
                Screen.height * PreferredHeightRatio);
            float windowHeight = Mathf.Min(preferredHeight, availableHeight);

            _windowRect = new Rect(
                ScreenMargin,
                ScreenMargin,
                availableWidth,
                windowHeight);
            _windowRect = GUI.Window(
                GetInstanceID(),
                _windowRect,
                DrawWindow,
                "运行日志",
                _windowStyle);
        }

        private void DrawWindow(int id)
        {
            int warningCount = 0;
            int errorCount = 0;
            for (int i = 0; i < _snapshot.Length; i++)
            {
                if (_snapshot[i].Type == LogType.Warning)
                    warningCount++;
                else if (IsError(_snapshot[i].Type))
                    errorCount++;
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(
                    "清空",
                    _toolbarButtonStyle,
                    GUILayout.Width(90f),
                    GUILayout.Height(36f)))
            {
                ClearLogs();
            }

            _autoScroll = GUILayout.Toggle(
                _autoScroll,
                "自动滚动",
                _toolbarButtonStyle,
                GUILayout.Width(140f),
                GUILayout.Height(36f));
            GUILayout.Space(12f);
            GUILayout.Label(
                $"总数 {_snapshot.Length}    警告 {warningCount}    错误 {errorCount}",
                _toolbarStyle,
                GUILayout.Height(36f));
            DrawCollapseButton(_toolbarButtonStyle);
            GUILayout.EndHorizontal();

            if (_autoScroll && _displayedVersion != _snapshotVersion)
                _scrollPosition.y = float.MaxValue;

            _scrollPosition = GUILayout.BeginScrollView(
                _scrollPosition,
                false,
                true,
                GUILayout.ExpandHeight(true));
            for (int i = 0; i < _snapshot.Length; i++)
            {
                LogEntry entry = _snapshot[i];
                GUILayout.Label(
                    $"[{entry.Time:HH:mm:ss}] [{entry.Type}] {entry.Message}",
                    ResolveLogStyle(entry.Type));

                if (IsError(entry.Type) &&
                    !string.IsNullOrWhiteSpace(entry.StackTrace))
                {
                    GUILayout.Label(entry.StackTrace, _stackTraceStyle);
                }
            }
            GUILayout.EndScrollView();
            _displayedVersion = _snapshotVersion;
        }

        private void OnLogMessageReceived(
            string condition,
            string stackTrace,
            LogType type)
        {
            var entry = new LogEntry(
                DateTime.Now,
                condition ?? string.Empty,
                stackTrace ?? string.Empty,
                type);

            lock (_syncRoot)
            {
                if (_entries.Count >= MaxEntries)
                    _entries.RemoveRange(0, Math.Min(50, _entries.Count));
                _entries.Add(entry);
                _logVersion++;
            }
        }

        private void RefreshSnapshot()
        {
            lock (_syncRoot)
            {
                if (_snapshotVersion == _logVersion)
                    return;

                _snapshot = _entries.ToArray();
                _snapshotVersion = _logVersion;
            }
        }

        private void ClearLogs()
        {
            lock (_syncRoot)
            {
                _entries.Clear();
                _logVersion++;
            }

            _snapshot = Array.Empty<LogEntry>();
            _snapshotVersion = -1;
            _displayedVersion = -1;
            _scrollPosition = Vector2.zero;
        }

        private GUIStyle ResolveLogStyle(LogType type)
        {
            if (type == LogType.Warning)
                return _warningStyle;
            return IsError(type) ? _errorStyle : _logStyle;
        }

        private static bool IsError(LogType type)
        {
            return type == LogType.Error ||
                   type == LogType.Assert ||
                   type == LogType.Exception;
        }

        private void EnsureStyles()
        {
            if (_windowStyle != null)
                return;

            int fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height / 42f), 16, 22);
            _windowStyle = new GUIStyle(GUI.skin.window)
            {
                fontSize = fontSize + 2,
                padding = new RectOffset(14, 14, 28, 12)
            };
            _toolbarStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                alignment = TextAnchor.MiddleLeft
            };
            _toolbarButtonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = fontSize,
                alignment = TextAnchor.MiddleCenter
            };
            _logStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                wordWrap = true,
                richText = false
            };
            _logStyle.normal.textColor = Color.white;
            _warningStyle = new GUIStyle(_logStyle);
            _warningStyle.normal.textColor = new Color(1f, 0.78f, 0.25f);
            _errorStyle = new GUIStyle(_logStyle);
            _errorStyle.normal.textColor = new Color(1f, 0.35f, 0.35f);
            _stackTraceStyle = new GUIStyle(_logStyle)
            {
                fontSize = Mathf.Max(14, fontSize - 2)
            };
            _stackTraceStyle.normal.textColor = new Color(1f, 0.58f, 0.58f);
        }

        private readonly struct LogEntry
        {
            public LogEntry(
                DateTime time,
                string message,
                string stackTrace,
                LogType type)
            {
                Time = time;
                Message = message;
                StackTrace = stackTrace;
                Type = type;
            }

            public DateTime Time { get; }
            public string Message { get; }
            public string StackTrace { get; }
            public LogType Type { get; }
        }
    }

    public sealed class LiveTestPanel : CollapsibleRuntimePanel
    {
        private const float ScreenMargin = 20f;
        private const float PreferredWindowWidth = 560f;
        private const float CollapsedWindowHeight = 590f;
        private const float ExpandedWindowHeight = 750f;

        private static readonly string[] GiftIds =
        {
            "112", "113", "114", "115",
            "13585", "11584", "12252", "5357", "11585",
            "11586", "5361", "5363", "5364", "12721"
        };

        private NetworkRuntime _runtime;
        private Rect _windowRect;
        private string _openId = "test-user-001";
        private string _nickname = "测试玩家";
        private string _status = "等待玩家测试操作";
        private bool _reconnecting;
        private int _giftIndex;
        private bool _giftMenuOpen;
        private Vector2 _scrollPosition;
        private GUIStyle _windowStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _textFieldStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _statusStyle;

        public void Initialize(NetworkRuntime runtime)
        {
            if (_runtime == runtime)
                return;
            if (_runtime != null)
                _runtime.LiveTestResponseReceived -= OnResponse;
            _runtime = runtime;
            if (_runtime != null)
                _runtime.LiveTestResponseReceived += OnResponse;
        }

        private void OnGUI()
        {
            if (_runtime == null)
                return;

            EnsureStyles();
            var collapsedButtonRect = new Rect(
                ScreenMargin,
                Mathf.Max(
                    ScreenMargin,
                    Screen.height - DefaultCollapsedButtonHeight - ScreenMargin),
                DefaultCollapsedButtonWidth,
                DefaultCollapsedButtonHeight);
            if (DrawCollapsedState(
                    collapsedButtonRect,
                    _buttonStyle,
                    "展开玩家测试"))
            {
                return;
            }

            float availableWidth = Mathf.Max(320f, Screen.width - ScreenMargin * 2f);
            float availableHeight = Mathf.Max(320f, Screen.height - ScreenMargin * 2f);
            float windowWidth = Mathf.Min(PreferredWindowWidth, availableWidth);
            float preferredHeight = _giftMenuOpen
                ? ExpandedWindowHeight
                : CollapsedWindowHeight;
            float windowHeight = Mathf.Min(preferredHeight, availableHeight);

            _windowRect = new Rect(
                ScreenMargin,
                Mathf.Max(ScreenMargin, Screen.height - windowHeight - ScreenMargin),
                windowWidth,
                windowHeight);
            _windowRect = GUI.Window(
                GetInstanceID(),
                _windowRect,
                DrawWindow,
                "直播玩家协议测试",
                _windowStyle);
        }

        private void DrawWindow(int id)
        {
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            DrawCollapseButton(_buttonStyle);
            GUILayout.EndHorizontal();

            _scrollPosition = GUILayout.BeginScrollView(
                _scrollPosition,
                false,
                true);
            GUILayout.Space(6f);
            bool isWss = _runtime.TransportMode == NetworkTransportMode.WebSocket;
            GUILayout.Label($"连接通道：{(isWss ? "WSS 公网" : "TCP 本地")} ({_runtime.CurrentEndpoint})", _labelStyle);
            bool prevToggleEnabled = GUI.enabled;
            GUI.enabled = prevToggleEnabled && !_reconnecting;
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(
                    isWss ? "● WSS 公网 (默认)" : "○ 切到 WSS 公网",
                    _buttonStyle,
                    GUILayout.Height(40f)))
            {
                if (!isWss)
                    SwitchTransportMode(NetworkTransportMode.WebSocket);
            }
            if (GUILayout.Button(
                    !isWss ? "● TCP 本地" : "○ 切到 TCP 本地",
                    _buttonStyle,
                    GUILayout.Height(40f)))
            {
                if (isWss)
                    SwitchTransportMode(NetworkTransportMode.Tcp);
            }
            GUILayout.EndHorizontal();
            GUI.enabled = prevToggleEnabled;

            GUILayout.Space(8f);
            GUILayout.Label("玩家 OpenId", _labelStyle);
            _openId = GUILayout.TextField(
                _openId,
                _textFieldStyle,
                GUILayout.Height(40f));
            GUILayout.Space(6f);
            GUILayout.Label("玩家昵称", _labelStyle);
            _nickname = GUILayout.TextField(
                _nickname,
                _textFieldStyle,
                GUILayout.Height(40f));
            GUILayout.Space(10f);

            bool actionEnabled = _runtime.IsAnchorSessionReady && !_reconnecting;
            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && actionEnabled;

            if (GUILayout.Button(
                    "1. 进入直播间",
                    _buttonStyle,
                    GUILayout.Height(44f)))
                SendEnter();

            GUILayout.Space(10f);
            GUILayout.Label("2. 选择阵营", _labelStyle);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button(
                    "红方（弹幕 1）",
                    _buttonStyle,
                    GUILayout.Height(44f)))
                SendCamp(1);
            if (GUILayout.Button(
                    "蓝方（弹幕 2）",
                    _buttonStyle,
                    GUILayout.Height(44f)))
                SendCamp(2);
            GUILayout.EndHorizontal();

            GUILayout.Space(10f);
            GUILayout.Label("3. 选择礼物", _labelStyle);
            if (GUILayout.Button(
                    $"礼物 ID：{GiftIds[_giftIndex]} ▼",
                    _buttonStyle,
                    GUILayout.Height(42f)))
                _giftMenuOpen = !_giftMenuOpen;

            if (_giftMenuOpen)
            {
                GUILayout.Space(6f);
                int selected = GUILayout.SelectionGrid(
                    _giftIndex,
                    GiftIds,
                    3,
                    _buttonStyle,
                    GUILayout.Height(130f));
                if (selected != _giftIndex)
                {
                    _giftIndex = selected;
                    _giftMenuOpen = false;
                }
            }

            GUILayout.Space(10f);
            if (GUILayout.Button(
                    "4. 点击送礼",
                    _buttonStyle,
                    GUILayout.Height(46f)))
                SendGift();

            GUI.enabled = previousEnabled;

            GUILayout.Space(12f);
            GUI.enabled = previousEnabled && !_reconnecting;
            if (GUILayout.Button(
                    _reconnecting ? "主播重新连接中..." : "主播重新连接",
                    _buttonStyle,
                    GUILayout.Height(46f)))
                ReconnectAnchor();
            GUI.enabled = previousEnabled;

            GUILayout.Space(12f);
            string displayedStatus = actionEnabled
                ? _status
                : _runtime?.LastStartResult?.TerminationMessage ?? "主播未连接，请先点击“主播重新连接”。";
            GUILayout.Label($"状态：{displayedStatus}", _statusStyle);
            GUILayout.EndScrollView();
        }

        private void EnsureStyles()
        {
            if (_windowStyle != null)
                return;

            int fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height / 32f), 18, 24);
            _windowStyle = new GUIStyle(GUI.skin.window)
            {
                fontSize = fontSize + 2,
                padding = new RectOffset(18, 18, 28, 16)
            };
            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                alignment = TextAnchor.MiddleLeft
            };
            _textFieldStyle = new GUIStyle(GUI.skin.textField)
            {
                fontSize = fontSize,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(10, 10, 6, 6)
            };
            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = fontSize,
                alignment = TextAnchor.MiddleCenter
            };
            _statusStyle = new GUIStyle(_labelStyle)
            {
                wordWrap = true
            };
        }

        private async void SendEnter()
        {
            try
            {
                long msgId = await _runtime.TestPlayerEnterAsync(_openId, ResolveNickname());
                _status = $"进入请求已发送，MsgId={msgId}";
            }
            catch (Exception ex)
            {
                _status = ex.Message;
                Debug.LogException(ex);
            }
        }

        private async void SendCamp(int camp)
        {
            try
            {
                long msgId = await _runtime.TestPlayerSelectCampAsync(
                    _openId,
                    ResolveNickname(),
                    camp);
                _status = $"阵营请求已发送，Camp={camp}，MsgId={msgId}";
            }
            catch (Exception ex)
            {
                _status = ex.Message;
                Debug.LogException(ex);
            }
        }

        private async void SendGift()
        {
            try
            {
                long msgId = await _runtime.TestPlayerGiftAsync(
                    _openId,
                    ResolveNickname(),
                    GiftIds[_giftIndex]);
                _status = $"送礼请求已发送，Gift={GiftIds[_giftIndex]}，MsgId={msgId}";
            }
            catch (Exception ex)
            {
                _status = ex.Message;
                Debug.LogException(ex);
            }
        }

        /// <summary>在测试悬浮窗中一键切换 WSS 与 TCP 传输通道，并在测试模式下自动使用新通道重连主播会话。</summary>
        private async void SwitchTransportMode(NetworkTransportMode targetMode)
        {
            if (_reconnecting)
                return;

            try
            {
                _reconnecting = true;
                string modeLabel = targetMode == NetworkTransportMode.WebSocket ? "WSS" : "TCP";
                _status = $"正在切换至 {modeLabel} 并重新连接主播...";
                AnchorSessionStartResult result =
                    await _runtime.SwitchTransportModeAsync(targetMode, reconnectTestSession: true);
                _status = result != null && result.Success
                    ? $"已切换至 {modeLabel} 并 Bind 成功"
                    : $"已切换至 {modeLabel}：{result?.Reason ?? "等待重连"}";
            }
            catch (Exception ex)
            {
                _status = $"切换传输模式失败：{ex.Message}";
                Debug.LogException(ex);
            }
            finally
            {
                _reconnecting = false;
            }
        }

        private async void ReconnectAnchor()
        {
            if (_reconnecting)
                return;

            try
            {
                _reconnecting = true;
                _status = "正在重新连接并 Bind 主播...";
                AnchorSessionStartResult result =
                    await _runtime.ReconnectTestSessionAsync();
                _status = result.Success
                    ? "主播重新连接并 Bind 成功"
                    : $"主播重新 Bind 失败：{result.Reason}";
            }
            catch (Exception ex)
            {
                _status = $"主播重新连接失败：{ex.Message}";
                Debug.LogException(ex);
            }
            finally
            {
                _reconnecting = false;
            }
        }

        private void OnResponse(LiveClientTestResponse response)
        {
            _status = response.Accepted
                ? $"{response.Action} 成功，EventId={response.EventId}"
                : $"{response.Action} 失败：{response.Reason}";
        }

        private string ResolveNickname()
        {
            return string.IsNullOrWhiteSpace(_nickname) ? _openId : _nickname;
        }

        private void OnDestroy()
        {
            if (_runtime != null)
                _runtime.LiveTestResponseReceived -= OnResponse;
        }
    }

    public sealed class EquipmentGmPanel : CollapsibleRuntimePanel
    {
        private const float ScreenMargin = 20f;
        private const float PreferredWindowWidth = 560f;
        private const float PreferredWindowHeight = 590f;

        private NetworkRuntime _runtime;
        private Rect _windowRect;
        private Vector2 _scrollPosition;
        private string _playerId = "1";
        private string _equipmentId = "334";
        private string _equipmentUid = string.Empty;
        private string _targetSlot = "1";
        private string _status = "先填写指定玩家的 PlayerId";
        private bool _sending;

        private GUIStyle _windowStyle;
        private GUIStyle _labelStyle;
        private GUIStyle _textFieldStyle;
        private GUIStyle _buttonStyle;
        private GUIStyle _statusStyle;

        public void Initialize(NetworkRuntime runtime)
        {
            if (_runtime == runtime)
                return;

            Unsubscribe();
            _runtime = runtime;
            if (_runtime == null)
                return;

            _runtime.EquipmentQueryResponseReceived += OnQueryResponse;
            _runtime.EquipmentCreateResponseReceived += OnCreateResponse;
            _runtime.EquipmentUpgradeResponseReceived += OnUpgradeResponse;
            _runtime.EquipmentEquipResponseReceived += OnEquipResponse;
            _runtime.EquipmentUnequipResponseReceived += OnUnequipResponse;
            _runtime.EquipmentChanged += OnChanged;
        }

        private void OnGUI()
        {
            if (_runtime == null)
                return;

            EnsureStyles();
            var collapsedButtonRect = new Rect(
                Mathf.Max(
                    ScreenMargin,
                    Screen.width - DefaultCollapsedButtonWidth - ScreenMargin),
                Mathf.Max(
                    ScreenMargin,
                    Screen.height - DefaultCollapsedButtonHeight - ScreenMargin),
                DefaultCollapsedButtonWidth,
                DefaultCollapsedButtonHeight);
            if (DrawCollapsedState(
                    collapsedButtonRect,
                    _buttonStyle,
                    "展开装备 GM"))
            {
                return;
            }

            float availableWidth = Mathf.Max(320f, Screen.width - ScreenMargin * 2f);
            float availableHeight = Mathf.Max(320f, Screen.height - ScreenMargin * 2f);
            float windowWidth = Mathf.Min(PreferredWindowWidth, availableWidth);
            float windowHeight = Mathf.Min(PreferredWindowHeight, availableHeight);

            _windowRect = new Rect(
                Mathf.Max(ScreenMargin, Screen.width - windowWidth - ScreenMargin),
                Mathf.Max(ScreenMargin, Screen.height - windowHeight - ScreenMargin),
                windowWidth,
                windowHeight);
            _windowRect = GUI.Window(
                GetInstanceID(),
                _windowRect,
                DrawWindow,
                "指定玩家装备 GM",
                _windowStyle);
        }

        private void DrawWindow(int id)
        {
            GUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            DrawCollapseButton(_buttonStyle);
            GUILayout.EndHorizontal();

            _scrollPosition = GUILayout.BeginScrollView(
                _scrollPosition,
                false,
                true);

            GUILayout.Space(8f);
            GUILayout.Label("玩家 PlayerId（必填，不是 OpenId）", _labelStyle);
            _playerId = GUILayout.TextField(
                _playerId,
                _textFieldStyle,
                GUILayout.Height(40f));
            GUILayout.Space(8f);

            bool previousEnabled = GUI.enabled;
            GUI.enabled = previousEnabled && !_sending;
            if (GUILayout.Button(
                    "查询该玩家装备",
                    _buttonStyle,
                    GUILayout.Height(44f)))
            {
                RunRequest(
                    () => _runtime.GmQueryEquipmentAsync(ParsePlayerId()),
                    "查询");
            }

            GUILayout.Space(14f);
            GUILayout.Label("装备配置 EquipmentId", _labelStyle);
            _equipmentId = GUILayout.TextField(
                _equipmentId,
                _textFieldStyle,
                GUILayout.Height(40f));
            if (GUILayout.Button(
                    "创建装备",
                    _buttonStyle,
                    GUILayout.Height(44f)))
            {
                RunRequest(
                    () => _runtime.GmCreateEquipmentAsync(
                        ParsePlayerId(),
                        ParsePositiveUInt(_equipmentId, "EquipmentId")),
                    "创建");
            }

            GUILayout.Space(14f);
            GUILayout.Label("装备实例 EquipmentUid", _labelStyle);
            _equipmentUid = GUILayout.TextField(
                _equipmentUid,
                _textFieldStyle,
                GUILayout.Height(40f));
            if (GUILayout.Button(
                    "升级装备",
                    _buttonStyle,
                    GUILayout.Height(44f)))
            {
                RunRequest(
                    () => _runtime.GmUpgradeEquipmentAsync(
                        ParsePlayerId(),
                        ParseEquipmentUid()),
                    "升级");
            }

            GUILayout.Space(10f);
            GUILayout.Label("目标槽位 TargetSlot", _labelStyle);
            _targetSlot = GUILayout.TextField(
                _targetSlot,
                _textFieldStyle,
                GUILayout.Height(40f));

            GUILayout.BeginHorizontal();
            if (GUILayout.Button(
                    "穿戴装备",
                    _buttonStyle,
                    GUILayout.Height(44f)))
            {
                RunRequest(
                    () => _runtime.GmEquipEquipmentAsync(
                        ParsePlayerId(),
                        ParseEquipmentUid(),
                        ParsePositiveUInt(_targetSlot, "TargetSlot")),
                    "穿戴");
            }
            if (GUILayout.Button(
                    "脱下装备",
                    _buttonStyle,
                    GUILayout.Height(44f)))
            {
                RunRequest(
                    () => _runtime.GmUnequipEquipmentAsync(
                        ParsePlayerId(),
                        ParseEquipmentUid()),
                    "脱下");
            }
            GUILayout.EndHorizontal();
            GUI.enabled = previousEnabled;

            GUILayout.Space(14f);
            GUILayout.Label($"状态：{_status}", _statusStyle);
            GUILayout.EndScrollView();
        }

        private async void RunRequest(Func<Task<long>> send, string operation)
        {
            if (_sending)
                return;

            try
            {
                _sending = true;
                long msgId = await send();
                _status = $"{operation}请求已发送，MsgId={msgId}，等待服务器回包";
            }
            catch (Exception ex)
            {
                _status = $"{operation}请求失败：{ex.Message}";
                Debug.LogException(ex);
            }
            finally
            {
                _sending = false;
            }
        }

        private void OnQueryResponse(S2CEquipmentQueryResponse response)
        {
            if (response.PlayerId != 0)
                _playerId = response.PlayerId.ToString();

            int count = response.Module?.Equipments.Count ?? 0;
            if (response.Accepted && count > 0)
                _equipmentUid = response.Module.Equipments[0].EquipmentUid.ToString();

            _status = response.Accepted
                ? $"查询成功：{count} 件装备，版本={response.ModuleVersion}"
                : $"查询失败：{response.Reason}";
        }

        private void OnCreateResponse(S2CEquipmentCreateResponse response)
        {
            UpdateIdentity(response.PlayerId, response.Equipment);
            _status = FormatMutationResult(
                "创建",
                response.Accepted,
                response.Reason,
                response.ModuleVersion,
                response.Equipment);
        }

        private void OnUpgradeResponse(S2CEquipmentUpgradeResponse response)
        {
            UpdateIdentity(response.PlayerId, response.Equipment);
            _status = FormatMutationResult(
                "升级",
                response.Accepted,
                response.Reason,
                response.ModuleVersion,
                response.Equipment);
        }

        private void OnEquipResponse(S2CEquipmentEquipResponse response)
        {
            UpdateIdentity(response.PlayerId, response.Equipment);
            _status = FormatMutationResult(
                "穿戴",
                response.Accepted,
                response.Reason,
                response.ModuleVersion,
                response.Equipment);
        }

        private void OnUnequipResponse(S2CEquipmentUnequipResponse response)
        {
            UpdateIdentity(response.PlayerId, response.Equipment);
            _status = FormatMutationResult(
                "脱下",
                response.Accepted,
                response.Reason,
                response.ModuleVersion,
                response.Equipment);
        }

        private void OnChanged(S2CEquipmentChangedNotify notify)
        {
            if (!ulong.TryParse(_playerId, out ulong selectedPlayerId) ||
                selectedPlayerId != notify.PlayerId)
            {
                return;
            }

            UpdateIdentity(notify.PlayerId, notify.Equipment);
            _status =
                $"服务器推送：{notify.ChangeType}，版本={notify.ModuleVersion}，" +
                FormatEquipment(notify.Equipment);
        }

        private void UpdateIdentity(ulong playerId, EquipmentData equipment)
        {
            if (playerId != 0)
                _playerId = playerId.ToString();
            if (equipment?.EquipmentUid > 0)
                _equipmentUid = equipment.EquipmentUid.ToString();
        }

        private static string FormatMutationResult(
            string operation,
            bool accepted,
            string reason,
            ulong moduleVersion,
            EquipmentData equipment)
        {
            return accepted
                ? $"{operation}成功：版本={moduleVersion}，{FormatEquipment(equipment)}"
                : $"{operation}失败：{reason}";
        }

        private static string FormatEquipment(EquipmentData equipment)
        {
            if (equipment == null)
                return "无装备数据";

            return
                $"Uid={equipment.EquipmentUid}，Id={equipment.EquipmentId}，" +
                $"等级={equipment.Level}，星级={equipment.Star}，" +
                $"品质={equipment.Quality}，槽位={equipment.EquippedSlot}";
        }

        private ulong ParsePlayerId()
        {
            return ParsePositiveULong(_playerId, "PlayerId");
        }

        private ulong ParseEquipmentUid()
        {
            return ParsePositiveULong(_equipmentUid, "EquipmentUid");
        }

        private static ulong ParsePositiveULong(string text, string fieldName)
        {
            if (!ulong.TryParse(text, out ulong value) || value == 0)
                throw new FormatException($"{fieldName} 必须是大于 0 的整数。");
            return value;
        }

        private static uint ParsePositiveUInt(string text, string fieldName)
        {
            if (!uint.TryParse(text, out uint value) || value == 0)
                throw new FormatException($"{fieldName} 必须是大于 0 的整数。");
            return value;
        }

        private void EnsureStyles()
        {
            if (_windowStyle != null)
                return;

            int fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height / 34f), 17, 23);
            _windowStyle = new GUIStyle(GUI.skin.window)
            {
                fontSize = fontSize + 2,
                padding = new RectOffset(18, 18, 28, 16)
            };
            _labelStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = fontSize,
                alignment = TextAnchor.MiddleLeft
            };
            _textFieldStyle = new GUIStyle(GUI.skin.textField)
            {
                fontSize = fontSize,
                alignment = TextAnchor.MiddleLeft,
                padding = new RectOffset(10, 10, 6, 6)
            };
            _buttonStyle = new GUIStyle(GUI.skin.button)
            {
                fontSize = fontSize,
                alignment = TextAnchor.MiddleCenter
            };
            _statusStyle = new GUIStyle(_labelStyle)
            {
                wordWrap = true
            };
        }

        private void Unsubscribe()
        {
            if (_runtime == null)
                return;

            _runtime.EquipmentQueryResponseReceived -= OnQueryResponse;
            _runtime.EquipmentCreateResponseReceived -= OnCreateResponse;
            _runtime.EquipmentUpgradeResponseReceived -= OnUpgradeResponse;
            _runtime.EquipmentEquipResponseReceived -= OnEquipResponse;
            _runtime.EquipmentUnequipResponseReceived -= OnUnequipResponse;
            _runtime.EquipmentChanged -= OnChanged;
        }

        private void OnDestroy()
        {
            Unsubscribe();
        }
    }
}
