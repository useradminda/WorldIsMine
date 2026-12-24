using System.Collections.Generic;
using Unity.Mathematics;
using UnityEngine;

public class LineFlyObject : FlyObjectLogicBase
{
    private float liveTime = 0;
    private float damageClipTime = 0;
    private int triggeredDamageCount;
    private bool damagePending;
    private Vector3 moveForward = Vector3.zero;
    private Vector3 curPos = Vector3.zero;
    private Vector3 originalEffectScale;

    /// <summary>按技能倍率缩放直线飞行特效，实际伤害半径仍取技能表的伤害范围。</summary>
    public override void SetFlyObjectInfo(FlyObjectCfg flyObjectCfg, Vector3 oriPos, Vector3 tarPos, UnitLogicBase atkUnitLogic, List<UnitLogicBase> targetLogicList, UnitLogicBase searchTargetUnit, SkillLogicBase skillLogic, int attackDamage, int uIndex)
    {
        base.SetFlyObjectInfo(flyObjectCfg, oriPos, tarPos, atkUnitLogic, targetLogicList, searchTargetUnit, skillLogic, attackDamage, uIndex);
        curPos = oriPos;
        moveForward = (tarPos - oriPos).normalized;
        if (!string.IsNullOrEmpty(flyObjectCfg.prefab))
        {
            mFlyObjectGob = UnitViewFactory.CreateGob(flyObjectCfg.prefab, curPos, moveForward);
            Transform effect = mFlyObjectGob.transform;
            originalEffectScale = effect.localScale;
            float scale = skillLogic.SkillCfg.effectScale;
            if (scale > 0f && scale != 1f)
                effect.localScale = originalEffectScale * scale;
        }

        liveTime = flyObjectCfg.liveTime;
        damageClipTime = flyObjectCfg.damClipTime;
        triggeredDamageCount = 0;
        damagePending = false;
    }

    public override void FlyObjectUpdate(float dt)
    {
        if (CanTriggerDamage())
        {
            damageClipTime -= dt;
            if (damageClipTime < 0 && !damagePending)
            {
                reqSearchTar();
                damagePending = true;
            }
        }

        updateMoveForward(dt);

        liveTime -= dt;
        if (liveTime < 0)
            die();
    }

    public override void FlyObjectLateUpdate(float dt)
    {
        if (!damagePending)
        {
            return;
        }
        setSearchTar();
        damage();
        triggeredDamageCount++;
        damageClipTime = mFlyObjectCfg.damClipTime;
        damagePending = false;
    }

    private bool CanTriggerDamage()
    {
        return mFlyObjectCfg.triggerDamageCount < 0 || triggeredDamageCount < mFlyObjectCfg.triggerDamageCount;
    }

    private int searchReqIndex = -1;
    List<int> resultUnitIndexList = new List<int>();
    List<int> resultUnitUidList = new List<int>();
    private int neastIndex = -1;
    private int randomIndex = -1;
    private void reqSearchTar()
    {
        searchReqIndex = MapCellManager.Instance.RequestSearch(curPos, mSkillLogic.SkillCfg.skillArea, mAtkUnitLogic.OtherCampTypeInt);
    }

    private void setSearchTar()
    {
        MapCellManager.Instance.GetResult(searchReqIndex, resultUnitIndexList, ref neastIndex, ref randomIndex);
        UnitTargetSnapshot.Capture(resultUnitIndexList, resultUnitUidList);
    }

    private void updateMoveForward(float dt)
    {
        curPos = curPos + moveForward * dt * mFlyObjectCfg.speed;
        if (mFlyObjectGob)
            mFlyObjectGob.transform.position = Vector3.Lerp(mFlyObjectGob.transform.position, curPos, dt * 3);
    }

    private void damage()
    {
        if (resultUnitIndexList.Count > 0)
        {
            for (int i = 0; i < resultUnitIndexList.Count; i++)
            {
                int unitIndex = resultUnitIndexList[i];
                if (!UnitTargetSnapshot.TryGet(resultUnitIndexList, resultUnitUidList, i, out UnitLogicBase tarUnitLogic) || tarUnitLogic.CampTypeInt == mAtkUnitLogic.CampTypeInt)
                {
                    continue;
                }
                BattleLogicDamageTools.DoDamage(mAtkUnitLogic, tarUnitLogic, GetFinalDamage(tarUnitLogic), resultUnitUidList[i], mSkillLogic.SkillCfg.dieType, curPos);
                mSkillLogic.ApplyBuffs(tarUnitLogic);
            }
        }
        DamageEnemyWallInArea(curPos, mSkillLogic.SkillCfg.skillArea);
    }

    /// <summary>正常结束与中途清场都先恢复原缩放，避免对象池串用不同星级的大小。</summary>
    public override void ClearForBattle()
    {
        if (mFlyObjectGob)
            mFlyObjectGob.transform.localScale = originalEffectScale;
        base.ClearForBattle();
    }

    /// <summary>到期后注销飞行器并归还特效。</summary>
    private void die()
    {
        UnitFactory.RemoveFlyObjectLogic(this);
        ClearForBattle();
    }
}
