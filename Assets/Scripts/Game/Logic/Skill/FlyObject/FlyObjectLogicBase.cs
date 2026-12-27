using System.Collections;
using System.Collections.Generic;

using UnityEngine;

public class FlyObjectLogicBase
{
    protected FlyObjectCfg mFlyObjectCfg;
    protected Vector3 mOriPos;
    protected Vector3 mTarPos;

    protected UnitLogicBase mAtkUnitLogic;
    protected List<UnitLogicBase> mTargetLogicList;
    protected UnitLogicBase mSearchTargetUnitLogic;
    protected SkillLogicBase mSkillLogic;

    protected int mAttackDamage;
    protected int mAttackUnitType;
    protected float mRestrainValue;

    protected GameObject mFlyObjectGob;

    private int flyUIndex;
    public int FlyUIndex => flyUIndex;

    public FlyObjectLogicBase()
    {

    }

    public virtual void SetFlyObjectInfo(FlyObjectCfg flyObjectCfg, Vector3 oriPos, Vector3 tarPos, UnitLogicBase atkUnitLogic, List<UnitLogicBase> targetLogicList, UnitLogicBase searchTargetUnitLogic, SkillLogicBase skillLogic, int attackDamage, int flyUIndex)
    {
        this.mFlyObjectCfg = flyObjectCfg;
        this.mOriPos = oriPos;
        this.mTarPos = tarPos;
        this.mAtkUnitLogic = atkUnitLogic;
        this.mTargetLogicList = targetLogicList;
        this.mSearchTargetUnitLogic = searchTargetUnitLogic;
        this.mSkillLogic = skillLogic;
        this.flyUIndex = flyUIndex;
        mAttackDamage = attackDamage;
        mAttackUnitType = atkUnitLogic.SoliderCfg.unitType;
        mRestrainValue = atkUnitLogic.SoliderCfg.restrainValue;
    }

    public virtual void FlyObjectUpdate(float dt)
    {

    }

    public virtual void FlyObjectLateUpdate(float dt)
    {
    }

    public virtual void ClearForBattle()
    {
        if (mFlyObjectGob != null && mFlyObjectCfg != null)
        {
            UnitViewFactory.RemoveGob(mFlyObjectCfg.prefab, mFlyObjectGob);
            mFlyObjectGob = null;
        }
    }

    public virtual void ArriveTarPos()
    {

    }

    protected int GetFinalDamage(UnitLogicBase target)
    {
        return -BattleLogicDamageTools.CalcFinalDamage(mAttackUnitType, target.SoliderCfg.unitType, mAttackDamage, mRestrainValue);
    }

    protected UnitLogicBase FindEnemyWallInArea(Vector3 center, float radius)
    {
        UnitLogicBase enemyWall = UnitManager.Instance.GetOtherWallLogic(mAtkUnitLogic.CampType);
        if (enemyWall == null || enemyWall.IsDead)
        {
            return null;
        }

        Vector3 wallPoint = enemyWall.GetClosestPoint(center);
        Vector3 offset = wallPoint - center;
        offset.y = 0f;
        return offset.sqrMagnitude <= radius * radius ? enemyWall : null;
    }

    /// <summary>只对范围内的敌方城门缩放本段最终伤害，包含速度或生命加成，不修改对其他单位的伤害。</summary>
    protected void DamageEnemyWallInArea(Vector3 center, float radius, float wallDamageScale = 1f)
    {
        UnitLogicBase enemyWall = FindEnemyWallInArea(center, radius);
        if (enemyWall == null || mSkillLogic == null)
        {
            return;
        }

        Vector3 hitPoint = enemyWall.GetClosestPoint(center);
        BattleLogicDamageTools.DoDamage(
            mAtkUnitLogic,
            enemyWall,
            Mathf.RoundToInt(GetFinalDamage(enemyWall) * wallDamageScale),
            enemyWall.UId,
            mSkillLogic.SkillCfg.dieType,
            hitPoint);
    }

    protected void CreateArriveEffect(Vector3 createPos)
    {
      if (mFlyObjectCfg.arrivePrefab == "")
          return;
       GameObject effect = UnitViewFactory.CreateGob(mFlyObjectCfg.arrivePrefab, createPos, Vector3.zero);
       effect.GetOrAddComponent<RecycleGobComponent>().SetRecycleGobTime(2f, mFlyObjectCfg.arrivePrefab);
    }

}
