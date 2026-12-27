using System.Collections.Generic;
using UnityEngine;

/// <summary>跟随施法者移动的范围飞行器，用于冲锋等持续造成周围伤害的技能。</summary>
public class AroundAreaFlyObject : FlyObjectLogicBase
{
    private float liveTime;
    private float damageClipTime;
    private int triggeredDamageCount;
    private bool damagePending;
    // 固定节拍的飞行器保留跨帧余量，最后一次命中可在到期帧的搜索完成后结算。
    private bool fixedInterval;
    private float wallDamageScale;
    private bool destroyed;
    private int snapshotDamage;
    private float attackAtCast;
    private Vector3 originalEffectScale;

    private readonly List<int> resultUnitIndexList = new List<int>();
    private readonly List<int> resultUnitUidList = new List<int>();
    private int nearestIndex = -1;
    private int randomIndex = -1;
    private int searchReqIndex = -1;

    /// <summary>重置伤害计数，并按技能朝向初始化随身特效。</summary>
    public override void SetFlyObjectInfo(
        FlyObjectCfg flyObjectCfg,
        Vector3 oriPos,
        Vector3 tarPos,
        UnitLogicBase atkUnitLogic,
        List<UnitLogicBase> targetLogicList,
        UnitLogicBase searchTargetUnit,
        SkillLogicBase skillLogic,
        int attackDamage,
        int uIndex)
    {
        base.SetFlyObjectInfo(flyObjectCfg, oriPos, tarPos, atkUnitLogic, targetLogicList, searchTargetUnit, skillLogic, attackDamage, uIndex);
        liveTime = flyObjectCfg.liveTime;
        damageClipTime = flyObjectCfg.damClipTime;
        ReadIntervalSettings(flyObjectCfg.flyParam);
        triggeredDamageCount = 0;
        damagePending = false;
        destroyed = false;
        searchReqIndex = -1;
        resultUnitIndexList.Clear();
        resultUnitUidList.Clear();
        snapshotDamage = attackDamage;
        attackAtCast = atkUnitLogic.Attack;
        mTarPos = atkUnitLogic.CurPos;
        mFlyObjectGob = skillLogic.CreateAroundAreaEffect(flyObjectCfg, mTarPos, tarPos - oriPos, searchTargetUnit);
        Transform effect = mFlyObjectGob.transform;
        originalEffectScale = effect.localScale;
        float scale = skillLogic.SkillCfg.effectScale;
        if (scale > 0f)
            effect.localScale = originalEffectScale * scale;
    }

    /// <summary>读取固定判定模式和可选城门系数，旧配置及其他随身范围技能保持全额伤害。</summary>
    private void ReadIntervalSettings(string param)
    {
        wallDamageScale = 1f;
        const string prefix = "fixedInterval,";
        fixedInterval = param == "fixedInterval";
        if (string.IsNullOrEmpty(param) || !param.StartsWith(prefix, System.StringComparison.Ordinal))
            return;

        fixedInterval = true;
        if (float.TryParse(param.Substring(prefix.Length), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out float scale)
            && scale >= 0f && !float.IsInfinity(scale))
            wallDamageScale = scale;
    }

    /// <summary>跟随施法者，并在伤害间隔结束后发起范围搜索。</summary>
    public override void FlyObjectUpdate(float dt)
    {
        if (destroyed)
        {
            return;
        }

        if (mAtkUnitLogic == null || mAtkUnitLogic.IsDead)
        {
            Die();
            return;
        }

        if (!CanTriggerDamage())
        {
            Die();
            return;
        }

        mTarPos = mAtkUnitLogic.CurPos;
        if (mFlyObjectGob != null)
        {
            mFlyObjectGob.transform.position = mTarPos;
        }

        if (CanTriggerDamage())
        {
            damageClipTime -= dt;
            if (damageClipTime <= (fixedInterval ? 0.00001f : 0f) && !damagePending)
            {
                searchReqIndex = MapCellManager.Instance.RequestSearch(
                    mTarPos,
                    mSkillLogic.SkillCfg.skillArea,
                    mAtkUnitLogic.OtherCampTypeInt);
                damagePending = searchReqIndex >= 0;
            }
        }

        liveTime -= dt;
        if (liveTime <= 0f && !(fixedInterval && damagePending))
        {
            Die();
        }
    }

    /// <summary>读取范围搜索结果并结算本次伤害。</summary>
    public override void FlyObjectLateUpdate(float dt)
    {
        if (destroyed || !damagePending)
        {
            return;
        }

        resultUnitIndexList.Clear();
        nearestIndex = -1;
        randomIndex = -1;
        MapCellManager.Instance.GetResult(searchReqIndex, resultUnitIndexList, ref nearestIndex, ref randomIndex);
        UnitTargetSnapshot.Capture(resultUnitIndexList, resultUnitUidList);
        Damage();

        triggeredDamageCount++;
        damageClipTime = fixedInterval
            ? Mathf.Max(0f, damageClipTime + mFlyObjectCfg.damClipTime)
            : mFlyObjectCfg.damClipTime;
        damagePending = false;
        searchReqIndex = -1;

        if (liveTime <= 0f || !CanTriggerDamage())
        {
            Die();
        }
    }

    /// <summary>判断剩余触发次数是否允许继续造成伤害。</summary>
    private bool CanTriggerDamage()
    {
        return mFlyObjectCfg.triggerDamageCount < 0
            || triggeredDamageCount < mFlyObjectCfg.triggerDamageCount;
    }

    /// <summary>对有效敌方目标施加伤害和效果，并结算城墙伤害。</summary>
    private void Damage()
    {
        if (mAtkUnitLogic == null || mAtkUnitLogic.IsDead)
        {
            return;
        }

        // 每段都从施法快照计算一次，敌军和城门共用本段伤害，再分别计算克制。
        mAttackDamage = mSkillLogic.GetTriggerDamage(snapshotDamage, attackAtCast);

        for (int i = 0; i < resultUnitIndexList.Count; i++)
        {
            if (!UnitTargetSnapshot.TryGet(resultUnitIndexList, resultUnitUidList, i, out UnitLogicBase target)
                || target == null
                || target.IsDead
                || target.CampTypeInt == mAtkUnitLogic.CampTypeInt)
            {
                continue;
            }

            BattleLogicDamageTools.DoDamage(
                mAtkUnitLogic,
                target,
                GetFinalDamage(target),
                resultUnitUidList[i],
                mSkillLogic.SkillCfg.dieType,
                mTarPos);
            mSkillLogic.ApplyBuffs(target);
        }
        DamageEnemyWallInArea(mTarPos, mSkillLogic.SkillCfg.skillArea, wallDamageScale);
    }

    /// <summary>战斗清理时回收飞行器。</summary>
    public override void ClearForBattle()
    {
        Die();
    }

    /// <summary>移除飞行器逻辑并将特效归还对象池。</summary>
    private void Die()
    {
        if (destroyed)
        {
            return;
        }

        destroyed = true;
        UnitFactory.RemoveFlyObjectLogic(this);
        if (mFlyObjectGob != null)
        {
            mFlyObjectGob.transform.localScale = originalEffectScale;
            UnitViewFactory.RemoveGob(mFlyObjectCfg.prefab, mFlyObjectGob);
            mFlyObjectGob = null;
        }
    }
}
