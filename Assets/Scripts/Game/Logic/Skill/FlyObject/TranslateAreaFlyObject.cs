using System.Collections.Generic;
using UnityEngine;

/// <summary>移形换位的传送区域，每次施放独立记录剩余额度和两类目标的消耗。</summary>
public class TranslateAreaFlyObject : FlyObjectLogicBase
{
    private int remainingCost;
    private int soldierCost;
    private int heroCost;
    private int soldierKillPercent;
    private int heroDamagePercent;
    private float radiusSquared;
    // 只有阵法覆盖回城点时才需要记录，防止同一次入阵每帧都触发传送。
    private readonly HashSet<(UnitLogicBase unit, int uid)> returnedInside = new HashSet<(UnitLogicBase, int)>();
    private System.Predicate<(UnitLogicBase unit, int uid)> hasLeftFormation;
    private bool HasBudget => remainingCost >= soldierCost || remainingCost >= heroCost;

    private int searchRequest = -1;
    private bool searchPending;
    private bool destroyed;
    private float liveTime;
    private readonly List<int> resultIndices = new List<int>();
    private readonly List<int> resultUids = new List<int>();
    private int nearestIndex = -1;
    private int randomIndex = -1;

    /// <summary>创建或复用阵法时，按本次飞行器配置重置传送额度和搜索状态。</summary>
    public override void SetFlyObjectInfo(
        FlyObjectCfg flyObjectCfg, Vector3 oriPos, Vector3 tarPos,
        UnitLogicBase atkUnitLogic, List<UnitLogicBase> targetLogicList,
        UnitLogicBase searchTargetLogic, SkillLogicBase skillLogic,
        int attackDamage, int flyUIndex)
    {
        base.SetFlyObjectInfo(flyObjectCfg, oriPos, tarPos, atkUnitLogic,
            targetLogicList, searchTargetLogic, skillLogic, attackDamage, flyUIndex);
        destroyed = false;
        searchPending = false;
        liveTime = flyObjectCfg.liveTime;
        ReadTranslateCosts(flyObjectCfg);
        radiusSquared = skillLogic.SkillCfg.skillArea * skillLogic.SkillCfg.skillArea;
        returnedInside.Clear();
        hasLeftFormation = HasLeftFormation;
        resultIndices.Clear();
        resultUids.Clear();
        mTarPos = tarPos;
        // 地面阵法使用固定朝向，阵边与下方传送搜索使用相同半径。
        mFlyObjectGob = UnitViewFactory.CreateGob(flyObjectCfg.prefab, mTarPos, Vector3.forward);
        if (mFlyObjectGob.TryGetComponent<BaguaFormation>(out var formation))
        {
            formation.Play(skillLogic.SkillCfg.skillArea, liveTime);
        }
    }

    /// <summary>前三项为总额度和两类单位的消耗，后两项可选，分别为小兵即死和武将最大生命伤害百分数。</summary>
    private void ReadTranslateCosts(FlyObjectCfg cfg)
    {
        soldierKillPercent = 0;
        heroDamagePercent = 0;
        if (!string.IsNullOrWhiteSpace(cfg.flyParam))
        {
            string[] parts = cfg.flyParam.Split(',');
            if ((parts.Length == 3 || parts.Length == 5)
                && int.TryParse(parts[0], out remainingCost) && remainingCost > 0
                && int.TryParse(parts[1], out soldierCost) && soldierCost > 0
                && int.TryParse(parts[2], out heroCost) && heroCost > 0)
            {
                if (parts.Length == 5)
                {
                    soldierKillPercent = ReadPercent(parts[3], cfg.id);
                    heroDamagePercent = ReadPercent(parts[4], cfg.id);
                }
                return;
            }

            Debug.LogWarning($"传送飞行器 {cfg.id} 的额度或参数数量无效，已使用默认值 100,1,20。");
        }

        remainingCost = 100;
        soldierCost = 1;
        heroCost = 20;
    }

    /// <summary>读取整数百分比，错误配置只关闭对应的附加效果。</summary>
    private static int ReadPercent(string value, int cfgId)
    {
        if (int.TryParse(value, out int percent) && percent >= 0 && percent <= 100)
            return percent;
        Debug.LogWarning($"传送飞行器 {cfgId} 的百分数 {value} 应为 0 到 100 的整数，本项按 0 处理。");
        return 0;
    }

    /// <summary>已回城单位离阵后可以再次被传送，死亡和复用的单位同时解除记录。</summary>
    private bool HasLeftFormation((UnitLogicBase unit, int uid) entry)
    {
        return entry.unit.UId != entry.uid || entry.unit.IsDead || entry.unit.Agenter == null
            || (entry.unit.CurPos - mTarPos).sqrMagnitude > radiusSquared;
    }

    /// <summary>在阵法有效且还有可用额度时搜索敌人。</summary>
    public override void FlyObjectUpdate(float dt)
    {
        if (destroyed) return;
        liveTime -= dt;
        if (!HasBudget || liveTime <= 0f)
        {
            Die();
            return;
        }
        if (returnedInside.Count > 0)
            returnedInside.RemoveWhere(hasLeftFormation);
        if (!searchPending)
        {
            searchRequest = MapCellManager.Instance.RequestSearch(
                mTarPos, mSkillLogic.SkillCfg.skillArea, mAtkUnitLogic.OtherCampTypeInt);
            searchPending = searchRequest >= 0;
        }
    }

    /// <summary>逐个检查传送消耗，跳过额度不足的目标，保留后续传送较低消耗单位的机会。</summary>
    public override void FlyObjectLateUpdate(float dt)
    {
        if (destroyed || !searchPending) return;
        resultIndices.Clear();
        nearestIndex = -1;
        randomIndex = -1;
        MapCellManager.Instance.GetResult(searchRequest, resultIndices, ref nearestIndex, ref randomIndex);
        UnitTargetSnapshot.Capture(resultIndices, resultUids);
        searchPending = false;

        for (int i = 0; i < resultIndices.Count && HasBudget; i++)
        {
            if (!UnitTargetSnapshot.TryGet(resultIndices, resultUids, i, out UnitLogicBase enemy)
                || enemy.UnitType == EUnitType.Wall || enemy.CampTypeInt == mAtkUnitLogic.CampTypeInt
                || BattleEngine.Instance == null || enemy.Agenter == null
                || (enemy.CurPos - mTarPos).sqrMagnitude > radiusSquared
                || returnedInside.Contains((enemy, enemy.UId)))
            {
                continue;
            }
            bool isHero = BattleDefine.IsHeroConfig(enemy.SoliderCfg);
            int translateCost = isHero ? heroCost : soldierCost;
            if (translateCost > remainingCost)
            {
                continue;
            }
            playTranslateEffect(enemy.CurPos);

            Vector3 doorPoint = BattleEngine.Instance.GetCityDoorPoint(enemy.CampType);
            enemy.TeleportTo(doorPoint, BattleEngine.Instance.GetCityDoorForward(enemy.CampType));
            remainingCost -= translateCost;
            if ((doorPoint - mTarPos).sqrMagnitude <= radiusSquared)
                returnedInside.Add((enemy, enemy.UId));
            ApplyTransferDamage(enemy, isHero, doorPoint);
        }

        if (!HasBudget)
        {
            Die();
        }
    }

    /// <summary>传送后按最大生命值伤害武将，士兵和器械共用即死概率，统一走战斗伤害及击杀结算。</summary>
    private void ApplyTransferDamage(UnitLogicBase enemy, bool isHero, Vector3 doorPoint)
    {
        int damage;
        if (isHero)
        {
            if (heroDamagePercent == 0) return;
            damage = Mathf.Max(1, Mathf.RoundToInt(enemy.Prop.MaxHp * (heroDamagePercent / 100f)));
        }
        else
        {
            if (soldierKillPercent == 0 || Random.Range(0, 100) >= soldierKillPercent) return;
            damage = enemy.Prop.Hp;
        }
        BattleLogicDamageTools.DoDamage(mAtkUnitLogic, enemy, -damage, enemy.UId, mSkillLogic.SkillCfg.dieType, doorPoint);
    }

    /// <summary>清场时回收阵法。</summary>
    public override void ClearForBattle()
    {
        Die();
    }

    /// <summary>释放阵法特效并移除飞行器，避免重复回收。</summary>
    private void Die()
    {
        if (destroyed) return;
        destroyed = true;
        returnedInside.Clear();
        if (mFlyObjectGob != null)
        {
            UnitViewFactory.RemoveGob(mFlyObjectCfg.prefab, mFlyObjectGob);
            mFlyObjectGob = null;
        }
        UnitFactory.RemoveFlyObjectLogic(this);
    }

    /// <summary>在目标传送前的位置播放特效。</summary>
    private void playTranslateEffect(Vector3 pos)
    {
        string arrivePrefab = mFlyObjectCfg.arrivePrefab;
        if (arrivePrefab == "")
            return;
        GameObject arrivePrefabGO = UnitViewFactory.CreateGob(arrivePrefab, pos, Vector3.forward);
        arrivePrefabGO.GetOrAddComponent<RecycleGobComponent>().SetRecycleGobTime(1, arrivePrefab);
    }
}

