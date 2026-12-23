using System.Collections.Generic;
using UnityEngine;

public class ArrowFlyObject : FlyObjectLogicBase
{
    private int targetUid;

    /// <summary>创建或复用飞箭，并将飞行轨迹交给弹道管理器。</summary>
    public override void SetFlyObjectInfo(FlyObjectCfg flyObjectCfg, Vector3 oriPos, Vector3 tarPos, UnitLogicBase atkUnitLogic, List<UnitLogicBase> targetLogicList, UnitLogicBase searchTargetUnit, SkillLogicBase skillLogic, int attackDamage, int flyUIndex)
    {
        oriPos = oriPos + new Vector3(0, 0.5f, 0);
        base.SetFlyObjectInfo(flyObjectCfg, oriPos, tarPos, atkUnitLogic, targetLogicList, searchTargetUnit, skillLogic, attackDamage, flyUIndex);
        // 弹道管理器随后会设置真实朝向，出池时使用单位前向，避免零向量触发旋转报错。
        mFlyObjectGob = UnitViewFactory.CreateGob(flyObjectCfg.prefab, tarPos, Vector3.forward);
        // 落空的箭只使用坐标计算弹道，不绑定任何单位。
        targetUid = searchTargetUnit?.UId ?? -1;
        int targetIndex = searchTargetUnit?.Index ?? -1;
        ProjectileJobManager.Instance.SpawnProjectile(atkUnitLogic.Index, targetIndex, oriPos, tarPos, mFlyObjectCfg.speed, targetUid, attackDamage, flyUIndex, mFlyObjectGob.transform, flyObjectCfg.flyType);
    }

    /// <summary>飞箭到达落点后仅对仍存活的原目标结算命中，落空也正常回收。</summary>
    public override void ArriveTarPos()
    {
        if (mSearchTargetUnitLogic != null && mSearchTargetUnitLogic.UId == targetUid && !mSearchTargetUnitLogic.IsDead)
        {
            CreateArriveEffect(mTarPos);
            damage();
        }
        die();
    }

    /// <summary>结算目标伤害并施加技能附带的状态。</summary>
    private void damage()
    {
        BattleLogicDamageTools.DoDamage(mAtkUnitLogic, mSearchTargetUnitLogic, GetFinalDamage(mSearchTargetUnitLogic), targetUid, mSkillLogic.SkillCfg.dieType, mTarPos);
        mSkillLogic.ApplyBuffs(mSearchTargetUnitLogic);
    }

    /// <summary>回收飞箭表现并移除飞行逻辑。</summary>
    private void die()
    {
        UnitViewFactory.RemoveGob(mFlyObjectCfg.prefab, mFlyObjectGob);
        UnitFactory.RemoveFlyObjectLogic(this);
    }

}
