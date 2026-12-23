using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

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

    /// <summary>在目标点创建或复用黑洞，让涡盘与当前技能的吸引范围和时长一致。</summary>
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

        // 基类已记录固定落点。对象池需要有效朝向，旧粒子预制体没有涡盘组件。
        mFlyObjectGob = UnitViewFactory.CreateGob(flyObjectCfg.prefab, mTarPos, Vector3.forward);
        if (mFlyObjectGob.TryGetComponent<GravityVortex>(out var vortex))
            vortex.Play(skillLogic.SkillCfg.skillArea, liveTime);
    }

    /// <summary>按配置维护黑洞存活时间和目标搜索间隔。</summary>
    public override void FlyObjectUpdate(float dt)
    {
        if (destroyed) return;
        if (mAtkUnitLogic == null || mAtkUnitLogic.IsDead) { Die(); return; }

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

    /// <summary>取回搜索结果，向有效敌人施加牵引。</summary>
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

    /// <summary>沿地面将目标拉向黑洞中心，并记录需要解除牵引的单位。</summary>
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

    /// <summary>战斗清理时提前结束黑洞。</summary>
    public override void ClearForBattle()
    {
        Die();
    }

    /// <summary>解除仍然有效的牵引，回收特效并移除飞行器逻辑。</summary>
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
