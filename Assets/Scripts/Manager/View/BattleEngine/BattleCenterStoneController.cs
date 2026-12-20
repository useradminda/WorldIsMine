using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>敌军首次越过战场中线时，由守方按阵营独立冷却释放火球。</summary>
public class BattleCenterStoneController : MonoBehaviour
{
    private const float GlobalStoneOriginHeight = 25f;
    private const float GlobalStoneFlightDistance = 80f;

    /// <summary>配置单个阵营的自动投石技能、冷却及连发参数。</summary>
    [Serializable]
    private class CampStoneConfig
    {
        [InspectorName("投石技能配置 ID")]
        public int skillId;
        [InspectorName("触发间隔（秒）"), Min(0.1f)]
        public float triggerInterval = 60f;
        [InspectorName("每次释放火球数量"), Min(1)]
        public int projectileCount = 1;
        [InspectorName("同批次火球间隔（秒）"), Min(0f)]
        public float projectileInterval = 0.5f;
    }

    public static BattleCenterStoneController Instance { get; private set; }

    [Header("投石配置")]
    [SerializeField] private bool enableCenterStone = true;
    [SerializeField] private int globalStoneFlyObjectId = 1001;
    [SerializeField] private CampStoneConfig redStone = new CampStoneConfig();
    [SerializeField] private CampStoneConfig blueStone = new CampStoneConfig();
    [Header("火球释放位置")]
    [SerializeField, Min(0f)] private float globalStoneOriginBackwardOffset = 10f;

    [Header("中线判定")]
    [SerializeField, Min(0f)] private float centerCrossPadding = 0.5f;

    private BattleEngine battleEngine;
    private Vector3 centerPoint;
    private Vector3 redForward;
    private Vector3 blueForward;
    private float redRemainTime;
    private float blueRemainTime;
    private bool redPending;
    private bool bluePending;
    private bool initialized;
    private bool battleFinished;

    /// <summary>开局或重开时重新计算中线并清空双方的冷却和待发请求。</summary>
    public void Initialize(BattleEngine engine)
    {
        if (battleEngine != null)
        {
            battleEngine.BattleFinishedFunction -= OnBattleFinished;
        }

        battleEngine = engine;
        initialized = false;
        battleFinished = false;
        redRemainTime = 0f;
        blueRemainTime = 0f;
        redPending = false;
        bluePending = false;

        if (battleEngine == null || battleEngine.BornConfigIns == null || !enableCenterStone)
        {
            return;
        }

        battleEngine.BattleFinishedFunction += OnBattleFinished;

        Vector3 redPoint = battleEngine.BornConfigIns.GetCityLogicPoint(ECampType.Red);
        Vector3 bluePoint = battleEngine.BornConfigIns.GetCityLogicPoint(ECampType.Blue);
        centerPoint = (redPoint + bluePoint) * 0.5f;
        redForward = battleEngine.BornConfigIns.GetForward(ECampType.Red);
        blueForward = battleEngine.BornConfigIns.GetForward(ECampType.Blue);
        redForward.y = 0f;
        blueForward.y = 0f;
        redForward = redForward.sqrMagnitude > 0.0001f ? redForward.normalized : Vector3.forward;
        blueForward = blueForward.sqrMagnitude > 0.0001f ? blueForward.normalized : -Vector3.forward;
        initialized = true;
    }

    /// <summary>注册供单位更新时调用的越线控制器。</summary>
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
    }

    /// <summary>推进双方冷却并处理冷却期间的越线请求。</summary>
    private void Update()
    {
        if (!initialized || battleFinished || battleEngine == null || !battleEngine.IsBattleStarted)
        {
            return;
        }

        redRemainTime = Mathf.Max(0f, redRemainTime - Time.deltaTime);
        blueRemainTime = Mathf.Max(0f, blueRemainTime - Time.deltaTime);
        TryProcessPending(ECampType.Red);
        TryProcessPending(ECampType.Blue);
    }

    /// <summary>触发和索敌都按越线单位自身的进攻方向判断，覆盖整条中线。</summary>
    private bool IsAcrossCenter(ECampType unitCamp, Vector3 position)
    {
        Vector3 forward = unitCamp == ECampType.Red ? redForward : blueForward;
        return Vector3.Dot(position - centerPoint, forward) >= centerCrossPadding;
    }

    /// <summary>每个存活士兵首次越线时通知守方，由守方决定是否立即发射。</summary>
    public void CheckUnitCrossing(UnitLogicBase unit)
    {
        if (!initialized || battleFinished || unit == null || unit.IsDead || unit.UnitType != EUnitType.Solider
            || unit.HasCrossedBattleCenter)
        {
            return;
        }

        if (!IsAcrossCenter(unit.CampType, unit.CurPos))
        {
            return;
        }

        unit.MarkCrossedBattleCenter();

        ECampType casterCamp = unit.CampType == ECampType.Red ? ECampType.Blue : ECampType.Red;
        NotifyCrossing(casterCamp);
    }

    /// <summary>冷却中的多次越线合并为一次待发请求，落点在实际释放时确定。</summary>
    private void NotifyCrossing(ECampType campType)
    {
        if (campType == ECampType.Red && redRemainTime > 0f)
        {
            redPending = true;
            return;
        }

        if (campType == ECampType.Blue && blueRemainTime > 0f)
        {
            bluePending = true;
            return;
        }

        TryCastStone(campType);
    }

    /// <summary>冷却结束后重新索敌，敌军已撤回或死亡时不向旧落点发射。</summary>
    private void TryProcessPending(ECampType campType)
    {
        if (campType == ECampType.Red && redRemainTime <= 0f && redPending)
        {
            redPending = false;
            TryCastStone(campType);
        }
        else if (campType == ECampType.Blue && blueRemainTime <= 0f && bluePending)
        {
            bluePending = false;
            TryCastStone(campType);
        }
    }

    /// <summary>向当前最近的越线敌人发射一批火球，创建成功后才开始冷却。</summary>
    private void TryCastStone(ECampType campType)
    {
        CampStoneConfig config = campType == ECampType.Red ? redStone : blueStone;
        if (config == null || config.skillId <= 0 || globalStoneFlyObjectId <= 0)
        {
            return;
        }

        Vector3 searchCenter = battleEngine.BornConfigIns.GetCityLogicPoint(campType);
        if (!TryFindNearestEnemyPosition(campType, searchCenter, out Vector3 enemyPosition))
        {
            return;
        }
        int projectileCount = Mathf.Max(1, config.projectileCount);
        int createdCount = 0;
        for (int i = 0; i < projectileCount; i++)
        {
            if (ApplySingleGlobalStoneAtPosition(campType, config.skillId, enemyPosition, i * Mathf.Max(0f, config.projectileInterval)))
            {
                createdCount++;
            }
        }

        if (createdCount <= 0)
        {
            return;
        }

        float interval = Mathf.Max(0.1f, config.triggerInterval);
        if (campType == ECampType.Red)
        {
            redRemainTime = interval;
        }
        else
        {
            blueRemainTime = interval;
        }
    }

    /// <summary>从已越线的敌军中选择距守方城门最近的目标，横向距离只参与排序。</summary>
    private bool TryFindNearestEnemyPosition(ECampType casterCamp, Vector3 searchCenter, out Vector3 enemyPosition)
    {
        enemyPosition = Vector3.zero;
        ECampType targetCamp = casterCamp == ECampType.Red ? ECampType.Blue : ECampType.Red;
        List<UnitLogicBase> enemyUnits = UnitManager.Instance.GetCampUnitList(targetCamp);
        UnitLogicBase nearestEnemy = null;
        float nearestDistance = float.MaxValue;
        for (int i = 0; i < enemyUnits.Count; i++)
        {
            UnitLogicBase enemy = enemyUnits[i];
            if (enemy == null || enemy.IsDead || enemy.UnitType != EUnitType.Solider)
            {
                continue;
            }

            Vector3 position = enemy.CurPos;
            if (!IsAcrossCenter(enemy.CampType, position))
            {
                continue;
            }

            Vector3 searchOffset = position - searchCenter;
            searchOffset.y = 0f;
            float distance = searchOffset.sqrMagnitude;

            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestEnemy = enemy;
            }
        }

        if (nearestEnemy == null)
        {
            return false;
        }

        enemyPosition = nearestEnemy.CurPos;
        return true;
    }

    /// <summary>读取技能和飞行物配置，创建单枚火球并设置发射延迟。</summary>
    private bool ApplySingleGlobalStoneAtPosition(
        ECampType casterCamp,
        int skillId,
        Vector3 targetPosition,
        float launchDelay)
    {
        FlyObjectCfg flyObjectCfg = FlyObjectCfgConfig.Ins.SearchById(globalStoneFlyObjectId);
        SkillCfg skillCfg = SkillCfgConfig.Ins.SearchById(skillId);
        UnitLogicBase attacker = UnitManager.Instance.GetPlayerLogic(casterCamp);
        if (flyObjectCfg == null || flyObjectCfg.flyType != "globalStone"
            || skillCfg == null || attacker == null)
        {
            return false;
        }

        int actualDamage = attacker.GetAttackDamage(skillCfg.skillDamageRate);

        Vector3 forward = battleEngine.BornConfigIns.GetForward(casterCamp).normalized;
        float originDistance = GlobalStoneFlightDistance + Mathf.Max(0f, globalStoneOriginBackwardOffset);
        Vector3 origin = targetPosition - forward * originDistance;
        origin.y = targetPosition.y + GlobalStoneOriginHeight;
        SkillLogicBase skillLogic = new SkillLogicBase(attacker, skillCfg);
        GlobalStoneFlyObject stoneFlyObject = FlyObjectFactory.CreateFlyObjectLogic(
            globalStoneFlyObjectId,
            origin,
            targetPosition,
            attacker,
            null,
            null,
            skillLogic,
            actualDamage) as GlobalStoneFlyObject;
        if (stoneFlyObject == null)
        {
            return false;
        }

        stoneFlyObject.SetLaunchDelay(launchDelay);
        return true;
    }

    /// <summary>结算时停止越线检测和待发请求。</summary>
    private void OnBattleFinished(ECampType winnerCamp)
    {
        battleFinished = true;
    }

    /// <summary>销毁时解除战斗事件订阅并清空实例引用。</summary>
    private void OnDestroy()
    {
        if (battleEngine != null)
        {
            battleEngine.BattleFinishedFunction -= OnBattleFinished;
        }
        if (Instance == this)
        {
            Instance = null;
        }
    }
}
