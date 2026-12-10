using System;
using System.Collections.Generic;
using UnityEngine;

public class BattleCenterStoneController : MonoBehaviour
{
    private const float GlobalStoneOriginHeight = 25f;
    private const float GlobalStoneFlightDistance = 80f;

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
    private Vector3 redPendingPosition;
    private Vector3 bluePendingPosition;
    private bool initialized;
    private bool battleFinished;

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

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
    }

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

    public void CheckUnitCrossing(UnitLogicBase unit)
    {

        if (!initialized || battleFinished || unit == null || unit.IsDead || unit.UnitType != EUnitType.Solider
            || unit.HasCrossedBattleCenter)
        {
            return;
        }

        Vector3 offset = unit.CurPos - centerPoint;
        offset.y = 0f;
        Vector3 campForward = unit.CampType == ECampType.Red ? redForward : blueForward;
        float depth = Vector3.Dot(offset, campForward);
        bool crossed = depth >= centerCrossPadding;
        if (!crossed)
        {
            return;
        }

        unit.MarkCrossedBattleCenter();

        ECampType casterCamp = unit.CampType == ECampType.Red ? ECampType.Blue : ECampType.Red;
        NotifyCrossing(casterCamp, unit.CurPos);
    }

    private void NotifyCrossing(ECampType campType, Vector3 position)
    {
        if (campType == ECampType.Red)
        {
            if (redRemainTime > 0f)
            {
                redPending = true;
                redPendingPosition = position;
                return;
            }

            TryCastStone(campType, position);
            return;
        }

        if (blueRemainTime > 0f)
        {
            bluePending = true;
            bluePendingPosition = position;
            return;
        }

        TryCastStone(campType, position);
    }

    private void TryProcessPending(ECampType campType)
    {
        if (campType == ECampType.Red && redRemainTime <= 0f && redPending)
        {
            redPending = false;
            TryCastStone(campType, redPendingPosition);
        }
        else if (campType == ECampType.Blue && blueRemainTime <= 0f && bluePending)
        {
            bluePending = false;
            TryCastStone(campType, bluePendingPosition);
        }
    }

    private void TryCastStone(ECampType campType, Vector3 targetPosition)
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

    private bool TryFindNearestEnemyPosition(ECampType casterCamp, Vector3 searchCenter, out Vector3 enemyPosition)
    {
        enemyPosition = Vector3.zero;
        ECampType targetCamp = casterCamp == ECampType.Red ? ECampType.Blue : ECampType.Red;
        List<UnitLogicBase> enemyUnits = UnitManager.Instance.GetCampUnitList(targetCamp);
        UnitLogicBase nearestEnemy = null;
        float nearestDistance = float.MaxValue;
        Vector3 campForward = casterCamp == ECampType.Red ? redForward : blueForward;
        float searchRadius = Vector3.Distance(searchCenter, centerPoint);
        float searchRadiusSqr = searchRadius * searchRadius;
        for (int i = 0; i < enemyUnits.Count; i++)
        {
            UnitLogicBase enemy = enemyUnits[i];
            if (enemy == null || enemy.IsDead || enemy.UnitType != EUnitType.Solider)
            {
                continue;
            }

            Vector3 centerOffset = enemy.CurPos - centerPoint;
            centerOffset.y = 0f;
            if (Vector3.Dot(centerOffset, campForward) < centerCrossPadding)
            {
                continue;
            }

            Vector3 searchOffset = enemy.CurPos - searchCenter;
            searchOffset.y = 0f;
            float distance = searchOffset.sqrMagnitude;
            if (distance > searchRadiusSqr)
            {
                continue;
            }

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

    private void OnBattleFinished(ECampType winnerCamp)
    {
        battleFinished = true;
    }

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
