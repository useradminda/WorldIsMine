using System.Collections.Generic;
using UnityEngine;

public class SkillRemoteSkill : SkillLogicBase
{
    public SkillRemoteSkill(UnitLogicBase ulb, SkillCfg skillCfg) : base(ulb, skillCfg)
    {
    }

    public override bool CanUseWithTarget(UnitLogicBase target)
    {
        return target != null && (BNormalSkill || target.UnitType != EUnitType.Wall);
    }

    /// <summary>仅普通弓箭在失去目标时保留发射动作。</summary>
    internal bool IsArrowNormalAttack =>
        BNormalSkill && FlyObjectCfgConfig.Ins.SearchById(SkillCfg.flyObjectId)?.flyType == "arrow";

    /// <summary>原目标失效时向起手落点发射无伤害箭，返回是否已处理本次普攻。</summary>
    internal bool TryFireMissedArrow(int originalTargetUid, Vector3 targetPosition)
    {
        if (UnitLogic.SearchTarget?.UId == originalTargetUid || !IsArrowNormalAttack)
            return false;

        FlyObjectFactory.CreateFlyObjectLogic(
            SkillCfg.flyObjectId, UnitLogic.CurPos, targetPosition, UnitLogic, null, null, this, 0);
        return true;
    }

    public void CreateStoneFlyObjectAtPosition(Vector3 targetPosition)
    {
        FlyObjectCfg flyObjectCfg = FlyObjectCfgConfig.Ins.SearchById(SkillCfg.flyObjectId);
        if (flyObjectCfg == null || flyObjectCfg.flyType != "stone" || UnitLogic == null || UnitLogic.IsDead)
        {
            return;
        }

        FlyObjectFactory.CreateFlyObjectLogic(
            SkillCfg.flyObjectId,
            UnitLogic.CurPos,
            targetPosition,
            UnitLogic,
            null,
            null,
            this,
            GetAttackDamageSnapshot());
    }

    /// <summary>按飞行器类型确定技能生效时的发射方向和目标点。</summary>
    public override void OnSkillDoEffect(UnitLogicBase target, List<int> resultUnitIndexList)
    {
        if (SkillCfg.needTarget == 2)
        {

            ApplyBuffs(UnitLogic);
            return;
        }

        FlyObjectCfg flyObjectCfg = FlyObjectCfgConfig.Ins.SearchById(SkillCfg.flyObjectId);
        bool isAreaFlyObject = flyObjectCfg != null
            && (flyObjectCfg.flyType == "area"
                || flyObjectCfg.flyType == "areaRandom"
                || flyObjectCfg.flyType == "blackHall"
                || flyObjectCfg.flyType == "translateArea");
        bool isPathFlyObject = flyObjectCfg != null && (flyObjectCfg.flyType == "line" || flyObjectCfg.flyType == "boomerang");
        bool isStoneFlyObject = flyObjectCfg != null && flyObjectCfg.flyType == "stone";

        if ((!isAreaFlyObject && !isPathFlyObject && !isStoneFlyObject && (target == null || target.IsDead))
            || (target != null && !BNormalSkill && target.UnitType == EUnitType.Wall))
        {
            return;
        }
        int flyCfgId = SkillCfg.flyObjectId;
        List<UnitLogicBase> targetLogicList = BuildTargetLogicList(resultUnitIndexList, target);
        Vector3 oriPos = UnitLogic.CurPos;
        Vector3 tarPos = target != null
            ? (target.IsDead ? target.CurPos : GetFlyTargetPosition(flyCfgId, target, targetLogicList))
            : DelayedTargetPosition;
        Vector3 attackDirection = tarPos - oriPos;
        attackDirection.y = 0f;
        if (attackDirection.sqrMagnitude > 0.0001f && UnitLogic.UnitView != null)
        {

            UnitLogic.UnitView.SetForwardForce(attackDirection.normalized);
        }
        FlyObjectFactory.CreateFlyObjectLogic(flyCfgId, oriPos, tarPos, UnitLogic, targetLogicList, target, this, GetAttackDamageSnapshot());
    }

    private List<UnitLogicBase> BuildTargetLogicList(List<int> resultUnitIndexList, UnitLogicBase primaryTarget)
    {
        List<UnitLogicBase> targetLogicList = new List<UnitLogicBase>();
        if (resultUnitIndexList != null)
        {
            for (int i = 0; i < resultUnitIndexList.Count; i++)
            {
                int unitIndex = resultUnitIndexList[i];
                if (unitIndex < 0 || unitIndex >= UnitManager.Instance.UnitList.Count)
                {
                    continue;
                }

                UnitLogicBase target = UnitManager.Instance.UnitList[unitIndex];
                if (target == null || target.IsDead || target.CampTypeInt == UnitLogic.CampTypeInt)
                {
                    continue;
                }

                targetLogicList.Add(target);
            }
        }

        if (primaryTarget != null && !primaryTarget.IsDead
            && primaryTarget.CampTypeInt != UnitLogic.CampTypeInt
            && !targetLogicList.Contains(primaryTarget))
        {
            targetLogicList.Add(primaryTarget);
        }

        return targetLogicList;
    }

    private Vector3 GetFlyTargetPosition(int flyCfgId, UnitLogicBase primaryTarget, List<UnitLogicBase> targetLogicList)
    {
        FlyObjectCfg flyObjectCfg = FlyObjectCfgConfig.Ins.SearchById(flyCfgId);
        bool isAreaFlyObject = flyObjectCfg != null
            && (flyObjectCfg.flyType == "area"
                || flyObjectCfg.flyType == "areaRandom"
                || flyObjectCfg.flyType == "blackHall"
                || flyObjectCfg.flyType == "translateArea");
        if (!isAreaFlyObject || targetLogicList == null || targetLogicList.Count == 0)
        {
            return primaryTarget.GetClosestPoint(UnitLogic.CurPos);
        }

        Vector3 center = Vector3.zero;
        int validCount = 0;
        for (int i = 0; i < targetLogicList.Count; i++)
        {
            UnitLogicBase target = targetLogicList[i];
            if (target == null || target.IsDead || target.CampTypeInt == UnitLogic.CampTypeInt)
            {
                continue;
            }

            center += target.CurPos;
            validCount++;
        }

        return validCount > 0
            ? center / validCount
            : (primaryTarget != null ? primaryTarget.CurPos : UnitLogic.CurPos);
    }
}
