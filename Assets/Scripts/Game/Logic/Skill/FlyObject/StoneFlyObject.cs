using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class StoneFlyObject : FlyObjectLogicBase
{
    private bool damagePending;
    public override void SetFlyObjectInfo(FlyObjectCfg flyObjectCfg, Vector3 oriPos, Vector3 tarPos, UnitLogicBase atkUnitLogic, List<UnitLogicBase> targetLogicList, UnitLogicBase searchTargetUnit, SkillLogicBase skillLogic, int attackDamage, int flyUIndex)
    {
        base.SetFlyObjectInfo(flyObjectCfg, oriPos, tarPos, atkUnitLogic, targetLogicList, searchTargetUnit, skillLogic, attackDamage, flyUIndex);
        // 从发射点出池，防止第一帧在目标处闪现。
        Vector3 direction = tarPos - oriPos;
        mFlyObjectGob = UnitViewFactory.CreateGob(flyObjectCfg.prefab, oriPos, direction.sqrMagnitude > 0.0001f ? direction : Vector3.forward);
        int targetIndex = searchTargetUnit != null ? searchTargetUnit.Index : -1;
        int targetUid = searchTargetUnit != null ? searchTargetUnit.UId : -1;
        ProjectileJobManager.Instance.SpawnProjectile(atkUnitLogic.Index, targetIndex, oriPos, tarPos, mFlyObjectCfg.speed, targetUid, attackDamage, flyUIndex, mFlyObjectGob.transform, flyObjectCfg.flyType);
    }

    public override void FlyObjectUpdate(float dt)
    {
    }

    public override void ArriveTarPos()
    {
        if (!damagePending)
        {
            reqSearchTar();
            damagePending = true;
        }
    }

    public override void FlyObjectLateUpdate(float dt)
    {
        if (!damagePending)
        {
            return;
        }
        setSearchTar();
        CreateArriveEffect(mTarPos);
        damage();
        die();
        damagePending = false;
    }

    private int searchReqIndex = -1;
    List<int> resultUnitIndexList = new List<int>();
    List<int> resultUnitUidList = new List<int>();
    private int neastIndex = -1;
    private int randomIndex = -1;
    private void reqSearchTar()
    {
        searchReqIndex = MapCellManager.Instance.RequestSearch(mTarPos, mSkillLogic.SkillCfg.skillArea, mAtkUnitLogic.OtherCampTypeInt);
    }

    private void setSearchTar()
    {
        MapCellManager.Instance.GetResult(searchReqIndex, resultUnitIndexList, ref neastIndex, ref randomIndex);
        UnitTargetSnapshot.Capture(resultUnitIndexList, resultUnitUidList);
    }

    private void damage()
    {
        if (resultUnitIndexList.Count > 0)
        {
            for (int i = 0; i < resultUnitIndexList.Count; i++)
            {
                if (!UnitTargetSnapshot.TryGet(resultUnitIndexList, resultUnitUidList, i, out UnitLogicBase tarUnitLogic) || tarUnitLogic.CampTypeInt == mAtkUnitLogic.CampTypeInt)
                {
                    continue;
                }
                BattleLogicDamageTools.DoDamage(mAtkUnitLogic, tarUnitLogic, GetFinalDamage(tarUnitLogic), resultUnitUidList[i], mSkillLogic.SkillCfg.dieType, mTarPos);
                mSkillLogic.ApplyBuffs(tarUnitLogic);
            }
        }

        if (mSearchTargetUnitLogic != null
            && !mSearchTargetUnitLogic.IsDead
            && mSearchTargetUnitLogic.UnitType == EUnitType.Wall)
        {

            BattleLogicDamageTools.DoDamage(
                mAtkUnitLogic,
                mSearchTargetUnitLogic,
                GetFinalDamage(mSearchTargetUnitLogic),
                mSearchTargetUnitLogic.UId,
                mSkillLogic.SkillCfg.dieType,
                mTarPos);
        }
        else
        {

            DamageEnemyWallInArea(mTarPos, mSkillLogic.SkillCfg.skillArea);
        }
    }

    private void die()
    {
        UnitFactory.RemoveFlyObjectLogic(this);
        UnitViewFactory.RemoveGob(mFlyObjectCfg.prefab, mFlyObjectGob);
    }
}
