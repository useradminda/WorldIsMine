using System.Collections.Generic;
using UnityEngine;

/// <summary>处理固定区域技能的定时判定，并为随机落点技能提供同一套命中与回收逻辑。</summary>
public class AreaFlyObject : FlyObjectLogicBase
{
    private float liveTime;
    private float timeToNextHit;
    private int triggeredDamageCount;
    private int searchRequest = -1;
    private bool released;
    private readonly List<int> targetIndices = new List<int>();
    private readonly List<int> targetUids = new List<int>();
    private AreaEffect fixedEffect;

    /// <summary>保存每个区域特效出池时的缩放，供释放和中途重开时还原。</summary>
    protected readonly struct AreaEffect
    {
        private readonly GameObject instance;
        private readonly Vector3 originalScale;

        /// <summary>按技能表设置本次播放尺寸，未填倍率时保留预制体大小。</summary>
        public AreaEffect(string prefab, Vector3 position, float scale)
        {
            instance = UnitViewFactory.CreateGob(prefab, position, Vector3.forward);
            originalScale = instance.transform.localScale;
            if (scale > 0f && scale != 1f)
                instance.transform.localScale = originalScale * scale;
        }

        /// <summary>还原缩放后再归还，避免同一预制体在不同星级间累乘。</summary>
        public void Recycle(string prefab)
        {
            instance.transform.localScale = originalScale;
            UnitViewFactory.RemoveGob(prefab, instance);
        }
    }

    /// <summary>建立一次施法的计时和命中记录，固定区域在创建时播放特效。</summary>
    public override void SetFlyObjectInfo(FlyObjectCfg flyObjectCfg, Vector3 oriPos, Vector3 tarPos, UnitLogicBase atkUnitLogic, List<UnitLogicBase> targetLogicList, UnitLogicBase searchTargetUnit, SkillLogicBase skillLogic, int attackDamage, int uIndex)
    {
        base.SetFlyObjectInfo(flyObjectCfg, oriPos, tarPos, atkUnitLogic, targetLogicList, searchTargetUnit, skillLogic, attackDamage, uIndex);
        liveTime = flyObjectCfg.liveTime;
        triggeredDamageCount = 0;
        searchRequest = -1;
        released = false;
        timeToNextHit = BeginArea();
    }

    /// <summary>固定落点直接显示表现，首次判定沿用飞行器配置的延迟。</summary>
    protected virtual float BeginArea()
    {
        fixedEffect = CreateAreaEffect();
        return mFlyObjectCfg.damClipTime;
    }

    /// <summary>在当前命中中心播放特效，视觉倍率不改变伤害半径。</summary>
    protected AreaEffect CreateAreaEffect()
    {
        return new AreaEffect(mFlyObjectCfg.prefab, mTarPos, mSkillLogic.SkillCfg.effectScale);
    }

    /// <summary>按间隔提交搜索，队列满时保留本次判定，下一帧重试。</summary>
    public override void FlyObjectUpdate(float dt)
    {
        if (released) return;
        liveTime -= dt;
        if (liveTime < 0f)
        {
            ClearForBattle();
            return;
        }

        if (mFlyObjectCfg.triggerDamageCount >= 0 && triggeredDamageCount >= mFlyObjectCfg.triggerDamageCount)
            return;

        timeToNextHit -= dt;
        if (timeToNextHit <= 0f && searchRequest < 0)
            searchRequest = RequestTargets();
    }

    /// <summary>按当前实际落点和技能伤害半径搜索敌军。</summary>
    protected virtual int RequestTargets()
    {
        return MapCellManager.Instance.RequestSearch(mTarPos, mSkillLogic.SkillCfg.skillArea, mAtkUnitLogic.OtherCampTypeInt);
    }

    /// <summary>地图搜索完成后只在实际结算时计次，随机选点阶段不消耗伤害次数。</summary>
    public override void FlyObjectLateUpdate(float dt)
    {
        if (searchRequest < 0) return;
        int nearest = -1, random = -1;
        MapCellManager.Instance.GetResult(searchRequest, targetIndices, ref nearest, ref random);
        searchRequest = -1;
        UnitTargetSnapshot.Capture(targetIndices, targetUids);
        if (!ResolveSearch(targetIndices, targetUids, random)) return;
        triggeredDamageCount++;
        timeToNextHit = NextDelay(timeToNextHit);
    }

    /// <summary>固定区域仍从本次结算开始计算下一段间隔。</summary>
    protected virtual float NextDelay(float remaining)
    {
        return mFlyObjectCfg.damClipTime;
    }

    /// <summary>在同一个落点结算单位和城门伤害，命中存活敌军时施加技能状态。</summary>
    protected virtual bool ResolveSearch(List<int> indices, List<int> uids, int randomIndex)
    {
        for (int i = 0; i < indices.Count; i++)
        {
            if (!UnitTargetSnapshot.TryGet(indices, uids, i, out UnitLogicBase target)
                || target.CampTypeInt == mAtkUnitLogic.CampTypeInt)
                continue;

            CreateArriveEffect(target.CurPos);
            BattleLogicDamageTools.DoDamage(mAtkUnitLogic, target, GetFinalDamage(target), uids[i], mSkillLogic.SkillCfg.dieType, mTarPos);
            mSkillLogic.ApplyBuffs(target);
        }
        DamageEnemyWallInArea(mTarPos, mSkillLogic.SkillCfg.skillArea);
        return true;
    }

    /// <summary>到期和战斗重开时取消待处理的搜索，并统一回收特效。</summary>
    public override void ClearForBattle()
    {
        if (released) return;
        released = true;
        searchRequest = -1;
        RecycleEffects();
        UnitFactory.RemoveFlyObjectLogic(this);
    }

    /// <summary>回收固定落点的单个特效。</summary>
    protected virtual void RecycleEffects()
    {
        fixedEffect.Recycle(mFlyObjectCfg.prefab);
        fixedEffect = default;
    }
}
