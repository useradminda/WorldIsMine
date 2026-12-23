using System.Collections.Generic;
using UnityEngine;

/// <summary>移形换位的传送区域，每次施放独立记录剩余额度和两类目标的消耗。</summary>
public class TranslateAreaFlyObject : FlyObjectLogicBase
{
    private int remainingCost;
    private int soldierCost;
    private int heroCost;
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

    /// <summary>按总额度、士兵消耗、武将消耗的顺序读取三个正整数，旧表留空时沿用原值。</summary>
    private void ReadTranslateCosts(FlyObjectCfg cfg)
    {
        if (!string.IsNullOrWhiteSpace(cfg.flyParam))
        {
            string[] parts = cfg.flyParam.Split(',');
            if (parts.Length == 3
                && int.TryParse(parts[0], out remainingCost) && remainingCost > 0
                && int.TryParse(parts[1], out soldierCost) && soldierCost > 0
                && int.TryParse(parts[2], out heroCost) && heroCost > 0)
                return;

            Debug.LogWarning($"传送飞行器 {cfg.id} 的 flyParam 应为三个正整数，已使用默认值 100,1,20。");
        }

        remainingCost = 100;
        soldierCost = 1;
        heroCost = 20;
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
                || enemy == null || enemy.IsDead || enemy.CampTypeInt == mAtkUnitLogic.CampTypeInt
                || BattleEngine.Instance == null || enemy.Agenter == null)
            {
                continue;
            }
            int translateCost = UnitFactory.IsHero(enemy.SoliderCfg.id) ? heroCost : soldierCost;
            if (translateCost > remainingCost)
            {
                continue;
            }
            playTranslateEffect(enemy.CurPos);

            Vector3 doorPoint = BattleEngine.Instance.GetCityDoorPoint(enemy.CampType);
            Vector3 doorForward = BattleEngine.Instance.GetCityDoorForward(enemy.CampType);
            enemy.TeleportTo(doorPoint, doorForward);
            remainingCost -= translateCost;
        }

        if (!HasBudget)
        {
            Die();
        }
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

