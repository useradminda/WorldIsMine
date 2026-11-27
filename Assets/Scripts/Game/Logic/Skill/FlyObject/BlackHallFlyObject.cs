using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>
/// 黑洞牵引飞行器。
/// 适用于范围控制技能，按周期搜索范围内敌人并通过 RVO 将其牵引向黑洞中心。
/// </summary>
public class BlackHallFlyObject : FlyObjectLogicBase
{
    private float liveTime;
    private float searchCooldown;
    private float pullMultiplier;
    private int searchRequest = -1;
    private bool searchPending;
    private bool destroyed;
    private readonly List<int> resultIndices = new List<int>();
    private readonly List<int> resultUids = new List<int>();
    private readonly Dictionary<UnitLogicBase, int> pulledTargets = new Dictionary<UnitLogicBase, int>();
    private int nearestIndex = -1;
    private int randomIndex = -1;

    public override void SetFlyObjectInfo(
        FlyObjectCfg flyObjectCfg, Vector3 oriPos, Vector3 tarPos,
        UnitLogicBase atkUnitLogic, List<UnitLogicBase> targetLogicList,
        UnitLogicBase searchTargetLogic, SkillLogicBase skillLogic,
        int attackDamage, int flyUIndex)
    {
        base.SetFlyObjectInfo(flyObjectCfg, oriPos, tarPos, atkUnitLogic,
            targetLogicList, searchTargetLogic, skillLogic, attackDamage, flyUIndex);
        liveTime = flyObjectCfg.liveTime;
        searchCooldown = 0f;
        searchPending = false;
        destroyed = false;
        resultIndices.Clear();
        resultUids.Clear();
        pulledTargets.Clear();

        if (!float.TryParse(flyObjectCfg.flyParam, NumberStyles.Float,
                CultureInfo.InvariantCulture, out pullMultiplier) || pullMultiplier <= 0f)
        {
            Debug.LogError($"BlackHall flyParam is invalid: {flyObjectCfg.flyParam}");
            Die();
            return;
        }

        mTarPos = tarPos;
        mFlyObjectGob = UnitViewFactory.CreateGob(flyObjectCfg.prefab, mTarPos, Vector3.zero);
    }

    public override void FlyObjectUpdate(float dt)
    {
        if (destroyed) return;
        if (mAtkUnitLogic == null || mAtkUnitLogic.IsDead) { Die(); return; }

        if (mFlyObjectGob != null) mFlyObjectGob.transform.position = mTarPos;
        liveTime -= dt;
        if (liveTime <= 0f) { Die(); return; }

        searchCooldown -= dt;
        if (!searchPending && searchCooldown <= 0f)
        {
            searchRequest = MapCellManager.Instance.RequestSearch(
                mTarPos, mSkillLogic.SkillCfg.skillArea, mAtkUnitLogic.OtherCampTypeInt);
            searchPending = searchRequest >= 0;
            searchCooldown = Mathf.Max(0.02f, mFlyObjectCfg.damClipTime);
        }
    }

    public override void FlyObjectLateUpdate(float dt)
    {
        if (destroyed || !searchPending) return;
        resultIndices.Clear();
        nearestIndex = -1;
        randomIndex = -1;
        MapCellManager.Instance.GetResult(searchRequest, resultIndices, ref nearestIndex, ref randomIndex);
        UnitTargetSnapshot.Capture(resultIndices, resultUids);
        searchPending = false;

        bool pulledAnyTarget = false;
        for (int i = 0; i < resultIndices.Count; i++)
        {
            if (!UnitTargetSnapshot.TryGet(resultIndices, resultUids, i, out UnitLogicBase target)
                || target == null || target.IsDead
                || target.CampTypeInt == mAtkUnitLogic.CampTypeInt)
            {
                continue;
            }

            pulledAnyTarget |= TryPullTarget(target);
        }

        if (!pulledAnyTarget && mTargetLogicList != null)
        {
            for (int i = 0; i < mTargetLogicList.Count; i++)
            {
                UnitLogicBase target = mTargetLogicList[i];
                if (target == null || target.IsDead
                    || target.CampTypeInt == mAtkUnitLogic.CampTypeInt)
                {
                    continue;
                }

                TryPullTarget(target);
            }
        }
    }

    /// <summary>
    /// 将单个有效目标的RVO期望速度指向黑洞中心。
    /// </summary>
    private bool TryPullTarget(UnitLogicBase target)
    {
        Vector3 pullDirection = mTarPos - target.CurPos;
        pullDirection.y = 0f;
        if (pullDirection.sqrMagnitude <= 0.0001f)
        {
            return false;
        }

        target.SetExternalPull(pullDirection.normalized, pullMultiplier, 0.12f);
        pulledTargets[target] = target.UId;
        return true;
    }

    public override void ClearForBattle()
    {
        Die();
    }

    private void Die()
    {
        if (destroyed) return;
        destroyed = true;
        foreach (KeyValuePair<UnitLogicBase, int> pair in pulledTargets)
        {
            if (pair.Key != null && pair.Key.UId == pair.Value)
            {
                pair.Key.ClearExternalPull();
            }
        }
        pulledTargets.Clear();
        if (mFlyObjectGob != null)
        {
            UnitViewFactory.RemoveGob(mFlyObjectCfg.prefab, mFlyObjectGob);
            mFlyObjectGob = null;
        }
        UnitFactory.RemoveFlyObjectLogic(this);
    }
}
