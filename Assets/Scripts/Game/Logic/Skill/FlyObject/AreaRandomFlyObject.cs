using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>处理雷电与冰箭等连续随机落点技能，每段先选敌，再以实际落点搜索受击单位。</summary>
public class AreaRandomFlyObject : AreaFlyObject
{
    private readonly List<AreaEffect> effects = new List<AreaEffect>();
    private Vector3 searchCenter;
    private float selectionRadius;
    private bool hasImpactPoint;

    /// <summary>第一段立即开始选点。填写飞行器参数时围绕初始落点选敌，留空沿用逐段追击。</summary>
    protected override float BeginArea()
    {
        searchCenter = mTarPos;
        hasImpactPoint = false;
        if (!float.TryParse(mFlyObjectCfg.flyParam, NumberStyles.Float, CultureInfo.InvariantCulture, out selectionRadius)
            || selectionRadius <= 0f || float.IsInfinity(selectionRadius) || float.IsNaN(selectionRadius))
            selectionRadius = 0f;
        return 0f;
    }

    /// <summary>扣除选点与结算经过的时间，防止逐段累积帧误差导致少触发一次。</summary>
    protected override float NextDelay(float remaining)
    {
        return Mathf.Max(0f, remaining + mFlyObjectCfg.damClipTime);
    }

    /// <summary>选点和伤害各使用一次地图查询，只有第二次查询使用实际冰爆或落雷的伤害范围。</summary>
    protected override int RequestTargets()
    {
        if (hasImpactPoint) return base.RequestTargets();
        return selectionRadius > 0f
            ? MapCellManager.Instance.RequestSearch(searchCenter, selectionRadius, mAtkUnitLogic.OtherCampTypeInt)
            : MapCellManager.Instance.RequestSearch(mTarPos, mSkillLogic.SkillCfg.skillArea, mAtkUnitLogic.OtherCampTypeInt);
    }

    /// <summary>首帧确定落点，下一帧在该位置播放特效并结算，不使用上一次搜索的名单造成伤害。</summary>
    protected override bool ResolveSearch(List<int> indices, List<int> uids, int randomIndex)
    {
        if (!hasImpactPoint)
        {
            mTarPos = SelectImpactPoint(indices, uids, randomIndex);
            hasImpactPoint = true;
            return false;
        }

        hasImpactPoint = false;
        effects.Add(CreateAreaEffect());
        return base.ResolveSearch(indices, uids, randomIndex);
    }

    /// <summary>优先使用地图随机目标，失效时顺延到其他存活敌军，没有敌人时仍在选区中心落下。</summary>
    private Vector3 SelectImpactPoint(List<int> indices, List<int> uids, int randomIndex)
    {
        int start = Mathf.Max(0, indices.IndexOf(randomIndex));
        for (int i = 0; i < indices.Count; i++)
        {
            int index = (start + i) % indices.Count;
            if (UnitTargetSnapshot.TryGet(indices, uids, index, out UnitLogicBase target)
                && target.CampTypeInt != mAtkUnitLogic.CampTypeInt)
                return target.CurPos;
        }
        return selectionRadius > 0f ? searchCenter : mTarPos;
    }

    /// <summary>结束时归还每一段独立的表现对象，避免重开后继续播放。</summary>
    protected override void RecycleEffects()
    {
        foreach (AreaEffect effect in effects)
            effect.Recycle(mFlyObjectCfg.prefab);
        effects.Clear();
    }
}
