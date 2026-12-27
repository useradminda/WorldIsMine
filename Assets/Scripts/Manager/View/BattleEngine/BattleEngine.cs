using Nebukam.ORCA;
using OfficeOpenXml.FormulaParsing.Excel.Functions.Math;
using System.Collections;
using System.Collections.Generic;
using System;
using Unity.Mathematics;
using UnityEngine;
using ZTools;
using WorldIsMine.Net.Services;

public class BattleEngine : MonoSingleton<BattleEngine>
{

    public ObstacleConfig ObstacleConfigIns;

    public BornConfig BornConfigIns;

    public BattleAutoSpawnController AutoSpawnController;

    public BattleCenterStoneController CenterStoneController;

    public BattleAutoGlobalWoodController AutoGlobalWoodController;

    [Header("交战示意特效")]
    public BattleClashEffectSettings ClashEffects = new BattleClashEffectSettings();
    [Header("士兵移动脚底烟雾")]
    public FootSmokeSettings FootSmoke = new FootSmokeSettings();
    [Header("战斗计时")]
    [SerializeField] private float battleDurationSeconds = 2400f;

    [Header("Legacy Debug")]
    [SerializeField]
    [Tooltip("旧数字键刷兵：1=红方100个，2=蓝方100个。正常联调必须关闭。")]
    private bool enableLegacySpawnHotkeys = false;

    private bool battleInit = false;
    private bool battleStarted = false;
    private bool battleFinished = false;
    internal readonly LiveBattleLifecycle LiveBattle = new LiveBattleLifecycle();
    private int redInfantrySpawnSegment;
    private int blueInfantrySpawnSegment;
    private BattleTimeManager battleTimeManager;
    private BattleHeroReviveManager heroReviveManager;
    private DoorEnviromentEffectManager doorEffects;
    private List<UnitLogicBase> collectingCreatedUnits;
    private const double WindowResizeDelay = 0.12;
    private Vector2Int appliedWindowSize;
    private Vector2Int observedWindowSize;
    private double resizeDeadline;

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    /// <summary>读取系统鼠标键状态，拖动窗口边框时鼠标事件由 Windows 接收。</summary>
    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int virtualKey);
#endif

    public event Action<ECampType> BattleFinishedFunction;
    public bool IsBattleStarted => battleStarted;
    public bool IsBattleFinished => battleFinished;

    /// <summary>设置初始窗口并初始化战斗组件。</summary>
    private void Awake()
    {

        ApplyDesignWindow();

        if (!WorldIsMine.Net.Platform.LivePlatform.Required)
            gameObject.GetOrAddComponent<UIOperateManager>();
        battleTimeManager = gameObject.GetOrAddComponent<BattleTimeManager>();
        heroReviveManager = gameObject.GetOrAddComponent<BattleHeroReviveManager>();
        doorEffects = gameObject.GetOrAddComponent<DoorEnviromentEffectManager>();
        gameObject.GetOrAddComponent<GlobalEventManager>();
        battleTimeManager.TimeReached += OnBattleTimeReached;
        battleInit = initBattle();
        if (WorldIsMine.Net.Platform.LivePlatform.Required)
        {
            enableLegacySpawnHotkeys = false;
            gameObject.GetOrAddComponent<WorldIsMine.Game.PK.LivePlatformBattleBridge>();
        }
        //StartBattle();
    }

    /// <summary>按设计分辨率 900×1600 打开窗口。</summary>
    private void ApplyDesignWindow()
    {
        appliedWindowSize = new Vector2Int(900, 1600);
        observedWindowSize = appliedWindowSize;
        Screen.SetResolution(appliedWindowSize.x, appliedWindowSize.y, FullScreenMode.Windowed);
    }

    /// <summary>等拖动结束且尺寸稳定后只校正一次，避免在拖动过程中反复重设窗口。</summary>
    private void EnforceDesignAspect()
    {
        Vector2Int size = new Vector2Int(Screen.width, Screen.height);
        if (Screen.fullScreen || size.x <= 0 || size.y <= 0)
        {
            observedWindowSize = Vector2Int.zero;
            resizeDeadline = 0;
            return;
        }

        if (size != observedWindowSize)
        {
            observedWindowSize = size;
            resizeDeadline = Time.unscaledTimeAsDouble + WindowResizeDelay;
            return;
        }

        if (resizeDeadline <= 0 || Time.unscaledTimeAsDouble < resizeDeadline)
        {
            return;
        }
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        // 兼容左右键互换，按住边框暂停移动时也要等松手。
        if (GetAsyncKeyState(0x01) < 0 || GetAsyncKeyState(0x02) < 0)
        {
            return;
        }
#endif

        resizeDeadline = 0;
        appliedWindowSize = GetDesignWindowSize(size, appliedWindowSize);
        if (size != appliedWindowSize)
        {
            Screen.SetResolution(appliedWindowSize.x, appliedWindowSize.y, FullScreenMode.Windowed);
        }
    }

    /// <summary>按拖动幅度较大的边取整到最近的 9×16 倍数，确保窗口像素宽高比精确。</summary>
    private static Vector2Int GetDesignWindowSize(Vector2Int size, Vector2Int previous)
    {
        int widthDelta = Mathf.Abs(size.x - previous.x);
        int heightDelta = Mathf.Abs(size.y - previous.y);
        int scale = widthDelta >= heightDelta ? (size.x + 4) / 9 : (size.y + 8) / 16;
        scale = Mathf.Max(1, scale);
        return new Vector2Int(9 * scale, 16 * scale);
    }

    /// <summary>处理窗口尺寸变化，并在战斗进行中更新各管理器。</summary>
    void Update()
    {
        EnforceDesignAspect();
        ExpireWaitingGifts();
        if (battleInit == false)
            return;
        // PK 快照或结算面板的再次开局都可能早于恢复许可。初始普通场仍由主播点击开始。
        if (!battleStarted && !battleFinished && LiveBattle.ShouldStart)
            StartBattle();
        if (battleFinished || !battleStarted)
            return;

        UnitManager.Instance.ManagerUpdate(Time.deltaTime);
        RvoManager.Instance.ManagerUpdate(Time.deltaTime);
        MapCellManager.Instance.ManagerUpdate(Time.deltaTime);
        ProjectileJobManager.Instance.ManagerUpdate(Time.deltaTime);
        FlyObjectManager.Instance.ManagerUpdate(Time.deltaTime);
        GlobalSkillManager.Instance.ManagerUpdate(Time.deltaTime);
        battleTimeManager?.ManagerUpdate(Time.deltaTime);
        if (battleFinished)
        {
            return;
        }

        UnitViewManager.Instance.ManagerUpdate(Time.deltaTime);
        BattleClashEffectManager.Instance.ManagerUpdate(Time.deltaTime);
        // 正式直播禁用本地刷兵快捷键，开发环境保留原有键盘操作。
        if (!WorldIsMine.Net.Platform.LivePlatform.Required)
            OperateManager.Instance.UpdateInput();
    }

    /// <summary>先处理到期特效，确保结算界面期间仍可回收，再执行战斗帧末逻辑。</summary>
    private void LateUpdate()
    {
        EffectRecycleManager.Tick(Time.timeAsDouble);
        if (battleInit == false)
            return;
        if (battleFinished || !battleStarted)
            return;

        MapCellManager.Instance.ManagerLateUpdate(Time.deltaTime);
        RvoManager.Instance.ManagerLateUpdate(Time.deltaTime);

        heroReviveManager?.ManagerUpdate(Time.deltaTime);
        UnitManager.Instance.ManagerLateUpdate(Time.deltaTime);
        ProjectileJobManager.Instance.ManagerLateUpdate(Time.deltaTime);
        FlyObjectManager.Instance.ManagerLateUpdate(Time.deltaTime);

        UnitViewManager.Instance.ManagerLateUpdate(Time.deltaTime);
        BattleClashEffectManager.Instance.ManagerLateUpdate(Time.deltaTime);
    }

    private void OnDestroy()
    {
        LocalRounds?.Finish();
        LiveBattle.CancelWaiting();
        ClearBattle();
        if (battleTimeManager != null)
        {
            battleTimeManager.TimeReached -= OnBattleTimeReached;
        }
        UnitManager.Instance.WallDestroyed -= OnWallDestroyed;
    }

    private void OnWallDestroyed(ECampType destroyedWallCamp)
    {
        if (battleFinished || LiveBattle.IsPk)
        {
            return;
        }

        ECampType winnerCamp = destroyedWallCamp == ECampType.Red
            ? ECampType.Blue
            : ECampType.Red;
        Victory(winnerCamp);
        Debug.Log($"Battle finished. DestroyedWall={destroyedWallCamp}, Winner={winnerCamp}");
    }

    private void ExpireWaitingGifts()
    {
        int expired = LiveBattle.ExpireWaiting(LocalGiftRounds.Now);
        if (expired > 0)
            Debug.LogWarning($"[DY] 普通场等待开局超时，{expired} 笔礼物未出兵、未确认履约。");
    }

    private static LocalGiftRounds LocalRounds => WorldIsMine.Net.Platform.LivePlatform.Required
        ? WorldIsMine.Net.Runtime.NetworkRuntime.Instance?.Client?.Player.LocalRounds : null;

    public bool StartBattle()
    {
        if (!WorldIsMine.Net.Platform.LivePlatform.CanStart)
            return false;
        if (!battleInit || battleFinished || battleStarted)
        {
            return false;
        }

        if (!LiveBattle.IsPk && LocalRounds?.TryStart() == false) return false;
        ExpireWaitingGifts();
        battleStarted = true;
        LiveBattle.StartRound();
        GlobalEventManager.Instance?.StartBattle();
        battleTimeManager?.StartTimer();
        for (int i = 0; i < UnitManager.Instance.UnitList.Count; i++)
        {
            UnitLogicBase unitLogic = UnitManager.Instance.UnitList[i];
            if (unitLogic == null || unitLogic.IsDead || unitLogic.UnitType == EUnitType.Wall)
            {
                continue;
            }

            ActivateUnit(unitLogic);
        }

        return true;
    }

    private void ActivateUnit(UnitLogicBase unitLogic)
    {
        if (unitLogic.SoliderCfg != null && unitLogic.SoliderCfg.unitType == 3)
        {
            unitLogic.StateMachine.ChangeState(EStateTyep.KnightCharge);
        }
        else
        {
            unitLogic.StateMachine.ChangeState(EStateTyep.Move);
        }
    }

    /// <summary>同局恢复不能重置本地战场。新局与旧普通场的队列、胜负和生成对象隔离。</summary>
    internal void BeginLivePk(string sessionId)
    {
        if (!battleInit || !LiveBattle.BeginPk(sessionId)) return;
        if (battleStarted || battleFinished)
            RestartBattle();
        StartBattle();
    }

    /// <summary>Win 和 End 可能先后到达。仅原局首次终局生效，分数与奖励由服务器结算。</summary>
    internal void EndLivePk(string sessionId, ECampType winnerCamp)
    {
        if (LiveBattle.EndPk(sessionId) && !battleFinished)
            FinishBattle(winnerCamp, false);
    }

    public void Victory(ECampType winnerCamp)
    {
        if (battleFinished || LiveBattle.IsPk) return;
        FinishBattle(winnerCamp, true);
    }

    private void FinishBattle(ECampType winnerCamp, bool localRewards)
    {
        if (localRewards) LocalRounds?.Finish();
        battleFinished = true;
        battleTimeManager?.PauseTimer();
        heroReviveManager?.ClearBattle();
        BattleMoviePanel.Instance?.Close();
        BattlePanel.Instance?.StopCityHpShake();
        if (localRewards)
        {
            BattleScoreManager.Instance.DistributeScorePool(winnerCamp);
            BattleScoreManager.Instance.DistributeVictoryPoints(winnerCamp);
        }
        BattleResultPanel.Instance?.ShowResult(winnerCamp);
        BattleFinishedFunction?.Invoke(winnerCamp);
    }

    private void OnBattleTimeReached()
    {
        if (battleFinished || LiveBattle.IsPk)
        {
            return;
        }

        UnitLogicBase redWall = UnitManager.Instance.GetWallLogic(ECampType.Red);
        UnitLogicBase blueWall = UnitManager.Instance.GetWallLogic(ECampType.Blue);
        if (redWall == null || blueWall == null)
        {
            return;
        }

        float redRate = redWall.Prop.MaxHp > 0 ? (float)redWall.Prop.Hp / redWall.Prop.MaxHp : 0f;
        float blueRate = blueWall.Prop.MaxHp > 0 ? (float)blueWall.Prop.Hp / blueWall.Prop.MaxHp : 0f;
        Victory(redRate >= blueRate ? ECampType.Red : ECampType.Blue);
    }

    public void JudgeBattleResult()
    {
        if (battleFinished || LiveBattle.IsPk)
        {
            return;
        }

        UnitLogicBase redWall = UnitManager.Instance.GetWallLogic(ECampType.Red);
        UnitLogicBase blueWall = UnitManager.Instance.GetWallLogic(ECampType.Blue);
        if (redWall != null && redWall.IsDead)
        {
            Victory(ECampType.Blue);
        }
        else if (blueWall != null && blueWall.IsDead)
        {
            Victory(ECampType.Red);
        }
    }

    /// <summary>清理本局战斗数据及表现，在单位回池前归还城门火焰和定时特效。</summary>
    public void ClearBattle()
    {
        if (!battleInit)
        {
            return;
        }

        battleStarted = false;
        battleFinished = true;
        doorEffects.ClearBattle();
        BattlePanel.Instance?.ClearBattle();
        redInfantrySpawnSegment = 0;
        blueInfantrySpawnSegment = 0;
        GlobalEventManager.Instance?.ClearBattle();
        battleTimeManager?.PauseTimer();
        heroReviveManager?.ClearBattle();
        FlyObjectManager.Instance.ClearAll();
        ProjectileJobManager.Instance.ManagerDestroy();
        GlobalSkillManager.Instance.ManagerDestroy();
        MapCellManager.Instance.ManagerDestroy();
        EffectRecycleManager.ClearBattle();
        UnitManager.Instance.ClearBattleUnits();
        BattlePanel.Instance?.RefreshCityHp();
        BattleHUDPanel.Instance?.ClearAll();
        UnitViewManager.Instance.ClearAll();
        BattleScoreManager.Instance.Reset();
        RvoManager.Instance.ManagerDestroy();
        BattleClashEffectManager.Instance.ManagerDestroy();
        FootSmokeManager.Instance.ManagerDestroy();
    }

    public bool RestartBattle()
    {
        if (!battleInit)
        {
            return false;
        }

        BattleResultPanel.Instance?.Hide();
        heroReviveManager?.RestartBattle();
        ClearBattle();

        UnitManager.Instance.SetBornConfig(BornConfigIns);
        UnitManager.Instance.ManagerInit();
        RvoManager.Instance.ManagerInit();
        MapCellManager.Instance.ManagerInit();
        MapCellManager.Instance.RebuildFromUnitList();
        ProjectileJobManager.Instance.ManagerInit();
        FlyObjectManager.Instance.ManagerInit();
        GlobalSkillManager.Instance.ManagerInit();
        GlobalSkillManager.Instance.SetBornConfig(BornConfigIns);
        UnitManager.Instance.SetSpawnHandler(CreateAvailableUnits);
        UnitManager.Instance.WallDestroyed -= OnWallDestroyed;
        UnitManager.Instance.WallDestroyed += OnWallDestroyed;

        if (ObstacleConfigIns != null)
        {
            RvoManager.Instance.SetBorderInfo(ObstacleConfigIns.GetComponent<ObstacleConfig>().BorderList);
        }

        BattleClashEffectManager.Instance.SetSettings(ClashEffects);
        BattleClashEffectManager.Instance.ManagerInit();
        FootSmokeManager.Instance.SetSettings(FootSmoke);
        FootSmokeManager.Instance.ManagerInit();
        UnitViewManager.Instance.ManagerInit();
        CreateWall();
        battleTimeManager?.ResetTimer(battleDurationSeconds);

        AutoSpawnController?.Initialize(this);
        CenterStoneController?.Initialize(this);
        AutoGlobalWoodController?.Initialize(this);
        battleStarted = false;
        battleFinished = false;
        redInfantrySpawnSegment = 0;
        blueInfantrySpawnSegment = 0;
        battleTimeManager?.ResetTimer(battleDurationSeconds);
        return true;
    }

    public void CreateWall()
    {
        if (BornConfigIns == null)
            return;

        CreateWallView(ECampType.Red);
        CreateWallView(ECampType.Blue);
    }

    public Vector3 GetCityDoorPoint(ECampType campType)
    {
        return BornConfigIns != null ? BornConfigIns.GetCityDoorPoint(campType) : Vector3.zero;
    }

    public Vector3 GetCityDoorForward(ECampType campType)
    {
        return BornConfigIns != null ? BornConfigIns.GetCityDoorForward(campType) : Vector3.forward;
    }

    /// <summary>创建阵营城门视图，使用本次实例的挂点和城门实际血量驱动火焰。</summary>
    private void CreateWallView(ECampType campType)
    {
        UnitLogicBase wallLogic = UnitManager.Instance.GetWallLogic(campType);
        if (wallLogic == null || wallLogic.SoliderCfg == null)
            return;

        Vector3 position = BornConfigIns.GetCityDoorPoint(campType);
        Vector3 forward = BornConfigIns.GetCityDoorForward(campType);
        if (forward.sqrMagnitude <= 0.0001f)
            forward = Vector3.forward;

        UnitView wallView = UnitViewFactory.CreateUnitView(
            wallLogic.SoliderCfg.prefab,
            position,
            forward,
            wallLogic);
        UnitViewManager.Instance.AddUnitViewImmediately(wallView, true);
        wallLogic.BindUnitView(wallView);
        doorEffects.BindDoor(campType, wallView.transform, wallLogic.Prop);
        BattlePanel.Instance?.RefreshCityHp();
    }

    public List<UnitLogicBase> CreateUnit(int cfgId, ECampType campType, int count)
    {
        collectingCreatedUnits = new List<UnitLogicBase>();
        CreateUnitInternal(cfgId, campType, count, false, false, Vector3.zero, Vector3.zero, null, null);
        List<UnitLogicBase> result = collectingCreatedUnits;
        collectingCreatedUnits = null;
        return result;
    }

    public List<UnitLogicBase> CreateUnit(int cfgId, ECampType campType, int count, BattlePlayer ownerPlayer)
    {
        return CreateUnit(cfgId, campType, count, ownerPlayer, 0);
    }

    /// <summary>按数量创建单位。士兵血条组编号会带进当场出生和之后排队补出的士兵。</summary>
    public List<UnitLogicBase> CreateUnit(int cfgId, ECampType campType, int count, BattlePlayer ownerPlayer, long soldierHudGroupId)
    {
        collectingCreatedUnits = new List<UnitLogicBase>();
        CreateUnitInternal(cfgId, campType, count, false, false, Vector3.zero, Vector3.zero, null, ownerPlayer, soldierHudGroupId);
        List<UnitLogicBase> result = collectingCreatedUnits;
        collectingCreatedUnits = null;
        return result;
    }

    public void CreateUnitAtPoint(int cfgId, ECampType campType, Vector3 spawnPoint, Vector3 spawnForward)
    {
        CreateUnitInternal(cfgId, campType, 1, false, true, spawnPoint, spawnForward, null, null);
    }

    public void CreateUnitAtPoint(int cfgId, ECampType campType, Vector3 spawnPoint, Vector3 spawnForward, BattlePlayer ownerPlayer)
    {
        CreateUnitInternal(cfgId, campType, 1, false, true, spawnPoint, spawnForward, null, ownerPlayer);
    }

    public void CreateReinforcementUnits(int cfgId, ECampType campType, List<Vector3> spawnPoints, Vector3 spawnForward)
    {
        CreateUnitInternal(cfgId, campType, spawnPoints.Count, true, true, Vector3.zero, spawnForward, spawnPoints, null);
    }

    /// <summary>按指定点创建援军，每名新建或复用的援军完成出场后执行本次召唤的回调。</summary>
    public void CreateReinforcementUnits(int cfgId, ECampType campType, List<Vector3> spawnPoints, Vector3 spawnForward,
        BattlePlayer ownerPlayer, Action<UnitLogicBase> onSpawned = null)
    {
        CreateUnitInternal(cfgId, campType, spawnPoints.Count, true, true, Vector3.zero, spawnForward, spawnPoints, ownerPlayer,
            onReinforcementSpawned: onSpawned);
    }

    /// <summary>普通士兵沿用排队规则，援军直接按圈生成。</summary>
    private void CreateUnitInternal(int cfgId, ECampType campType, int count, bool isReinforcement,
        bool hasSpawnPoint, Vector3 spawnPoint, Vector3 spawnForward, List<Vector3> spawnPoints = null, BattlePlayer ownerPlayer = null,
        long soldierHudGroupId = 0, Action<UnitLogicBase> onReinforcementSpawned = null)
    {
        if (battleFinished == true)
            return;
        if (count <= 0)
        {
            return;
        }

        if (!isReinforcement && !UnitFactory.IsHero(cfgId))
        {
            if (UnitManager.Instance.HasWaitingRequest(campType))
            {
                UnitManager.Instance.EnqueueSpawn(cfgId, campType, count, isReinforcement,
                    hasSpawnPoint, spawnPoint, spawnForward, spawnPoints, ownerPlayer, soldierHudGroupId);
                return;
            }

            int creatableCount = UnitFactory.GetCreatableUnitCount(cfgId, campType, count, isReinforcement);
            if (creatableCount < count)
            {
                if (creatableCount > 0)
                {
                    CreateAvailableUnits(cfgId, campType, creatableCount, isReinforcement,
                        hasSpawnPoint, spawnPoint, spawnForward, spawnPoints, ownerPlayer, soldierHudGroupId);
                }

                UnitManager.Instance.EnqueueSpawn(cfgId, campType, count - creatableCount, isReinforcement,
                    hasSpawnPoint, spawnPoint, spawnForward, spawnPoints, ownerPlayer, soldierHudGroupId);
                return;
            }
        }

        CreateAvailableUnits(cfgId, campType, count, isReinforcement, hasSpawnPoint, spawnPoint, spawnForward, spawnPoints, ownerPlayer,
            soldierHudGroupId, onReinforcementSpawned);
    }

    /// <summary>保留原有等待队列的创建接口，队列出兵不附加召唤技能的状态。</summary>
    private int CreateAvailableUnits(int cfgId, ECampType campType, int count, bool isReinforcement,
        bool hasSpawnPoint, Vector3 spawnPoint, Vector3 spawnForward, List<Vector3> spawnPoints, BattlePlayer ownerPlayer, long soldierHudGroupId)
    {
        return CreateAvailableUnits(cfgId, campType, count, isReinforcement, hasSpawnPoint, spawnPoint, spawnForward,
            spawnPoints, ownerPlayer, soldierHudGroupId, null);
    }

    /// <summary>绑定单位、表现与状态机后再触发出生效果，避免复用时速度被重置。</summary>
    private int CreateAvailableUnits(int cfgId, ECampType campType, int count, bool isReinforcement,
        bool hasSpawnPoint, Vector3 spawnPoint, Vector3 spawnForward, List<Vector3> spawnPoints, BattlePlayer ownerPlayer,
        long soldierHudGroupId, Action<UnitLogicBase> onReinforcementSpawned)
    {
        int creatableCount = UnitFactory.GetCreatableUnitCount(cfgId, campType, count, isReinforcement);
        if (creatableCount <= 0)
        {
            return 0;
        }

        Vector3 forward = hasSpawnPoint && spawnForward.sqrMagnitude > 0.0001f
            ? spawnForward.normalized
            : BornConfigIns.GetForward(campType);
        Vector3 baseBornPoint = hasSpawnPoint ? spawnPoint : BornConfigIns.GetBornPoint(campType);
        SoliderCfg soliderCfg = SoliderCfgConfig.Ins.SearchById(cfgId);
        float unitRadius = soliderCfg != null ? soliderCfg.radius : 1.5f;
        bool isHeroConfig = UnitFactory.IsHero(cfgId);
        bool isKnightConfig = soliderCfg != null && soliderCfg.unitType == 3;

        bool useInfantrySpawnSegments = !hasSpawnPoint && !isReinforcement && !isHeroConfig && !isKnightConfig;
        int infantrySpawnSegment = useInfantrySpawnSegments ? GetNextInfantrySpawnSegment(campType) : 1;

        for (int i = 0; i < creatableCount; i++)
        {
            bool isHero = isHeroConfig;
            Vector3 bornPoint = isReinforcement
                ? spawnPoints[i]
                : hasSpawnPoint
                    ? baseBornPoint
                : isHero
                    ? GetHeroCreatePoint(campType, forward, unitRadius)
                    : isKnightConfig
                        ? GetCreatePoint(baseBornPoint, forward, i, creatableCount, unitRadius)
                        : GetInfantryCreatePoint(baseBornPoint, forward, i, creatableCount, unitRadius, infantrySpawnSegment);
            bornPoint = RvoManager.Instance.ClampPositionInsideBorder(bornPoint, unitRadius);

            UnitLogicBase unitLogic = UnitFactory.GetUnitCatch(cfgId, bornPoint, forward, campType, isReinforcement, ownerPlayer);

            if(unitLogic == null)
            {
                unitLogic = UnitFactory.CreateUnit(cfgId, forward, campType, UnitManager.Instance.UnitList.Count, isReinforcement, ownerPlayer);
                if (unitLogic == null)
                {
                    return i;
                }
                Agent agent = UnitFactory.CreateAgent(bornPoint, forward, unitLogic.Prop.Radius, unitLogic.Prop.MaxSpeed, unitLogic.SoliderCfg.myLayer, unitLogic.SoliderCfg.ignoreLayer);
                unitLogic.BindAgent(agent);

                UnitManager.Instance.AddUnitImmediately(unitLogic);
                RvoManager.Instance.AddAgentImmediately(unitLogic.Agenter);
                MapCellManager.Instance.AddUnit(unitLogic.Agenter.pos, unitLogic.CampTypeInt);
            }
            else
            {
                UnitManager.Instance.RegisterReusedUnit(unitLogic);
                RvoManager.Instance.AddAgentImmediately(unitLogic.Agenter);
            }

            UnitView unityView = UnitViewFactory.CreateUnitView(unitLogic.SoliderCfg.prefab, bornPoint, forward, unitLogic);
            UnitViewManager.Instance.AddUnitViewImmediately(unityView, true);
            unitLogic.BindUnitView(unityView);

            unitLogic.Agenter.pos = bornPoint;
            unitLogic.Agenter.DirtyPos = true;
            unitLogic.Agenter.prefVelocity = Vector3.zero;
            unitLogic.Agenter.velocity = Vector3.zero;

            collectingCreatedUnits?.Add(unitLogic);
            if (isHero)
            {
                // 初次创建和对象池复用都在成功出场后登记，援军不占用玩家的召唤名额。
                if (!isReinforcement)
                {
                    BattlePlayerManager.Instance.RecordHeroSummon(unitLogic.OwnerPlayer.UId, cfgId);
                }
                BattleHUDPanel.Instance?.CreateHeroHud(unitLogic);
            }
            else if (soldierHudGroupId > 0)
            {
                BattleHUDPanel.Instance?.AddSoldierToGroup(soldierHudGroupId, unitLogic, ownerPlayer);
            }

            unitLogic.InitStateMachine();
            if (!battleStarted)
            {
                unitLogic.StateMachine.ChangeState(EStateTyep.Idle);
                unitLogic.UnitView.ActionFlowComponent.PlayAction(EActionType.wait);
            }
            else if (unitLogic.SoliderCfg != null && unitLogic.SoliderCfg.unitType == 3)
            {
                unitLogic.StateMachine.ChangeState(EStateTyep.KnightCharge);
            }
            else
            {
                unitLogic.StateMachine.ChangeState(EStateTyep.Move);
            }
            onReinforcementSpawned?.Invoke(unitLogic);
        }

        return creatableCount;
    }

    private Vector3 GetCreatePoint(
        Vector3 bornPoint,
        Vector3 forward,
        int unitIndex,
        int totalCount,
        float unitRadius)
    {
        float spacing = Mathf.Max(0.1f, unitRadius * 2f + BattleDefine.SpawnUnitPadding);
        int columns = Mathf.Max(1, Mathf.FloorToInt(BattleDefine.AreaTotalWith / spacing));
        columns = Mathf.Min(columns, Mathf.Max(1, totalCount));
        int row = unitIndex / columns;
        int column = unitIndex % columns;
        int unitsInRow = Mathf.Min(columns, totalCount - row * columns);

        float centeredColumn = column - (unitsInRow - 1) * 0.5f;
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        Vector3 rowOffset = -forward * row * spacing;
        Vector3 columnOffset = right * centeredColumn * spacing;
        return bornPoint + rowOffset + columnOffset;
    }

    private int GetNextInfantrySpawnSegment(ECampType campType)
    {
        if (campType == ECampType.Red)
        {
            int segment = redInfantrySpawnSegment;
            redInfantrySpawnSegment = (redInfantrySpawnSegment + 1) % BattleDefine.InfantrySpawnSegmentCount;
            return segment;
        }

        int blueSegment = blueInfantrySpawnSegment;
        blueInfantrySpawnSegment = (blueInfantrySpawnSegment + 1) % BattleDefine.InfantrySpawnSegmentCount;
        return blueSegment;
    }

    private Vector3 GetInfantryCreatePoint(
        Vector3 bornPoint,
        Vector3 forward,
        int unitIndex,
        int totalCount,
        float unitRadius,
        int segmentIndex)
    {
        float spacing = Mathf.Max(0.1f, unitRadius * 2f + BattleDefine.SpawnUnitPadding);
        int columns = BattleDefine.InfantrySpawnVerticalCount;
        int columnIndex = unitIndex % columns;
        int rowIndex = unitIndex / columns;
        int unitsInRow = Mathf.Min(columns, totalCount - rowIndex * columns);
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        float centeredColumn = columnIndex - (unitsInRow - 1) * 0.5f;
        Vector3 columnOffset = right * centeredColumn * spacing;
        Vector3 rowOffset = -forward * rowIndex * spacing;
        float segmentOffset = (segmentIndex - 1) * BattleDefine.InfantrySpawnSegmentOffset;
        return bornPoint + right * segmentOffset + columnOffset + rowOffset;
    }

    /// <summary>计算英雄召唤和复活的出生点：城门逻辑点加左右随机偏移。</summary>
    public Vector3 GetHeroCreatePoint(ECampType campType, Vector3 forward, float unitRadius)
    {
        Vector3 logicDoorPoint = BornConfigIns.GetCityLogicPoint(campType);
        Vector3 right = Vector3.Cross(Vector3.up, forward).normalized;
        float maxLateralOffset = Mathf.Min(12f, Mathf.Max(0f, BattleDefine.AreaTotalWith * 0.5f - unitRadius - BattleDefine.SpawnUnitPadding));
        float randomLateralOffset = UnityEngine.Random.Range(-maxLateralOffset, maxLateralOffset);
        return logicDoorPoint + right * randomLateralOffset;
    }

    private bool initBattle()
    {
        if (BornConfigIns == null)
        {
            Debug.LogError("没有出生位置信息");
            return false;
        }

        UnitManager.Instance.SetBornConfig(BornConfigIns);
        UnitManager.Instance.ManagerInit();
        RvoManager.Instance.ManagerInit();
        MapCellManager.Instance.ManagerInit();
        ProjectileJobManager.Instance.ManagerInit();
        FlyObjectManager.Instance.ManagerInit();

        GlobalSkillManager.Instance.ManagerInit();
        GlobalSkillManager.Instance.SetBornConfig(BornConfigIns);

        UnitManager.Instance.SetSpawnHandler(CreateAvailableUnits);
        UnitManager.Instance.WallDestroyed += OnWallDestroyed;

        if (ObstacleConfigIns == null)
        {
            Debug.LogError("没有边界障碍信息");
        }
        else
        {
            RvoManager.Instance.SetBorderInfo(ObstacleConfigIns.GetComponent<ObstacleConfig>().BorderList);
        }

        BattleClashEffectManager.Instance.SetSettings(ClashEffects);
        BattleClashEffectManager.Instance.ManagerInit();
        FootSmokeManager.Instance.SetSettings(FootSmoke);
        FootSmokeManager.Instance.ManagerInit();

        UnitViewManager.Instance.ManagerInit();
        CreateWall();
        battleTimeManager?.Initialize(battleDurationSeconds);

        if (AutoSpawnController == null)
        {
            AutoSpawnController = GetComponent<BattleAutoSpawnController>();
        }
        if (AutoSpawnController != null)
        {
            AutoSpawnController.Initialize(this);
        }

        if (CenterStoneController == null)
        {
            CenterStoneController = GetComponent<BattleCenterStoneController>();
        }
        if (CenterStoneController != null)
        {
            CenterStoneController.Initialize(this);
        }

        if (AutoGlobalWoodController == null)
        {
            AutoGlobalWoodController = GetComponent<BattleAutoGlobalWoodController>();
        }
        if (AutoGlobalWoodController != null)
        {
            AutoGlobalWoodController.Initialize(this);
        }

        return true;
    }
}

/// <summary>只暂存开局前或结算驻留时新收的普通场出兵。战场内已部分生成的旧请求仍随清场取消。</summary>
internal sealed class LiveBattleLifecycle
{
    private const int MaxWaiting = 4096;
    private double _nextExpiry = double.PositiveInfinity;
    private readonly Queue<(double Deadline, Action<bool> Resume)> _waiting =
        new Queue<(double Deadline, Action<bool> Resume)>();
    private Func<bool> _restartSession;
    public string SessionId { get; private set; }
    public bool IsPk => SessionId != null;

    /// <summary>仅保留原场次已点击的再次开局。由 StartBattle 在每次尝试时核对直播就绪。</summary>
    public void RequestLocalRestart(Func<bool> sameSession)
    {
        if (!IsPk) _restartSession = sameSession;
    }

    public bool ShouldStart
    {
        get
        {
            if (_restartSession?.Invoke() == false) _restartSession = null;
            return IsPk || _restartSession != null;
        }
    }

    public bool BeginPk(string sessionId)
    {
        if (string.IsNullOrEmpty(sessionId) || SessionId == sessionId) return false;
        SessionId = sessionId;
        CancelWaiting();
        return true;
    }

    public bool EndPk(string sessionId)
    {
        if (!IsPk || SessionId != sessionId) return false;
        SessionId = null;
        return true;
    }

    public bool WaitForLocalRound(Action<bool> resume, double now)
    {
        if (IsPk || _waiting.Count >= MaxWaiting) return false;
        double deadline = now + LocalGiftRounds.WaitSeconds;
        _waiting.Enqueue((deadline, resume));
        _nextExpiry = Math.Min(_nextExpiry, deadline);
        return true;
    }

    public int ExpireWaiting(double now)
    {
        if (now < _nextExpiry) return 0;
        // 重连暂存的旧包可能晚于新包入队，不能仅凭队首判断所有礼物都未到期。
        _nextExpiry = double.PositiveInfinity;
        int expired = 0;
        for (int remaining = _waiting.Count; remaining > 0; --remaining)
        {
            var item = _waiting.Dequeue();
            if (item.Deadline <= now)
            {
                item.Resume(false);
                expired++;
            }
            else
            {
                _waiting.Enqueue(item);
                _nextExpiry = Math.Min(_nextExpiry, item.Deadline);
            }
        }
        return expired;
    }

    public void StartRound()
    {
        _restartSession = null;
        _nextExpiry = double.PositiveInfinity;
        while (_waiting.Count > 0) _waiting.Dequeue().Resume(!IsPk);
    }

    public void CancelWaiting()
    {
        _restartSession = null;
        _nextExpiry = double.PositiveInfinity;
        while (_waiting.Count > 0) _waiting.Dequeue().Resume(false);
    }
}
