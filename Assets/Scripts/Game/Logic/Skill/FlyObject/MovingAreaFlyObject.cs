using System.Collections.Generic;
using UnityEngine;

/// <summary>沿路径持续命中的飞行器，统一管理表现、范围伤害、冰冻等技能效果及回收。</summary>
public abstract class MovingAreaFlyObject : FlyObjectLogicBase
{
    protected Vector3 curPos;
    protected Vector3 moveForward;
    protected bool smoothFollow;
    private float damageClipTime;
    private int triggeredDamageCount;
    private bool damagePending;
    private Vector3 originalEffectScale;
    private int searchReqIndex;
    private readonly List<int> resultUnitIndexList = new List<int>();
    private readonly List<int> resultUnitUidList = new List<int>();
    private int nearestIndex = -1;
    private int randomIndex = -1;

    /// <summary>由具体轨迹确定初始位置与朝向，在创建特效前调用。</summary>
    protected abstract void InitializePath();

    /// <summary>更新命中中心和朝向，轨迹到期或抵达终点时返回真。</summary>
    protected abstract bool AdvancePath(float dt);

    /// <summary>确定施法时的水平朝向，目标重合时沿角色朝向或阵营前进方向发射。</summary>
    protected Vector3 GetLaunchDirection()
    {
        Vector3 direction = mTarPos - mOriPos;
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.0001f)
        {
            direction = mAtkUnitLogic.TargetForward;
            direction.y = 0f;
        }
        if (direction.sqrMagnitude < 0.0001f)
            return mAtkUnitLogic.CampType == ECampType.Red ? Vector3.forward : Vector3.back;
        return direction.normalized;
    }

    /// <summary>初始化本次飞行的路径和表现，伤害半径独立使用技能表配置。</summary>
    public override void SetFlyObjectInfo(FlyObjectCfg flyObjectCfg, Vector3 oriPos, Vector3 tarPos, UnitLogicBase atkUnitLogic, List<UnitLogicBase> targetLogicList, UnitLogicBase searchTargetUnit, SkillLogicBase skillLogic, int attackDamage, int uIndex)
    {
        base.SetFlyObjectInfo(flyObjectCfg, oriPos, tarPos, atkUnitLogic, targetLogicList, searchTargetUnit, skillLogic, attackDamage, uIndex);
        InitializePath();
        if (!string.IsNullOrEmpty(flyObjectCfg.prefab))
        {
            mFlyObjectGob = UnitViewFactory.CreateGob(flyObjectCfg.prefab, curPos, moveForward);
            Transform effect = mFlyObjectGob.transform;
            originalEffectScale = effect.localScale;
            float scale = skillLogic.SkillCfg.effectScale;
            if (scale > 0f && scale != 1f)
                effect.localScale = originalEffectScale * scale;
        }

        damageClipTime = flyObjectCfg.damClipTime;
        triggeredDamageCount = 0;
        damagePending = false;
    }

    /// <summary>同步路径、特效与搜索位置，旧版平滑直线保留移动前采样的时序。</summary>
    public override void FlyObjectUpdate(float dt)
    {
        Vector3 previousPos = curPos;
        if (AdvancePath(dt))
        {
            UnitFactory.RemoveFlyObjectLogic(this);
            ClearForBattle();
            return;
        }

        if (mFlyObjectGob)
        {
            Transform effect = mFlyObjectGob.transform;
            if (smoothFollow)
                effect.position = Vector3.Lerp(effect.position, curPos, dt * 3f);
            else
                effect.SetPositionAndRotation(curPos, Quaternion.LookRotation(moveForward));
        }

        if (damagePending || (mFlyObjectCfg.triggerDamageCount >= 0 && triggeredDamageCount >= mFlyObjectCfg.triggerDamageCount))
            return;
        damageClipTime -= dt;
        if (damageClipTime >= 0f)
            return;

        Vector3 center = smoothFollow ? previousPos : curPos;
        searchReqIndex = MapCellManager.Instance.RequestSearch(center, mSkillLogic.SkillCfg.skillArea, mAtkUnitLogic.OtherCampTypeInt);
        damagePending = true;
    }

    /// <summary>空间查询完成后结算本次命中的敌军、技能附带效果和城门伤害。</summary>
    public override void FlyObjectLateUpdate(float dt)
    {
        if (!damagePending)
            return;

        damagePending = false;
        triggeredDamageCount++;
        damageClipTime = mFlyObjectCfg.damClipTime;
        MapCellManager.Instance.GetResult(searchReqIndex, resultUnitIndexList, ref nearestIndex, ref randomIndex);
        UnitTargetSnapshot.Capture(resultUnitIndexList, resultUnitUidList);
        for (int i = 0; i < resultUnitIndexList.Count; i++)
        {
            if (!UnitTargetSnapshot.TryGet(resultUnitIndexList, resultUnitUidList, i, out UnitLogicBase target) || target.CampType == mAtkUnitLogic.CampType)
                continue;

            BattleLogicDamageTools.DoDamage(mAtkUnitLogic, target, GetFinalDamage(target), resultUnitUidList[i], mSkillLogic.SkillCfg.dieType, curPos);
            mSkillLogic.ApplyBuffs(target);
        }
        DamageEnemyWallInArea(curPos, mSkillLogic.SkillCfg.skillArea);
    }

    /// <summary>到期或重开时取消待结算的伤害，恢复原始缩放并归还特效。</summary>
    public override void ClearForBattle()
    {
        damagePending = false;
        if (mFlyObjectGob)
            mFlyObjectGob.transform.localScale = originalEffectScale;
        base.ClearForBattle();
    }
}
