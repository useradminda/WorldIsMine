using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>驱动马超和许褚的冲锋，按各自的技能配置计算速度倍率。</summary>
public class PushSkill : SkillLogicBase
{
    private const float DefaultSpeedMultiplier = 1.5f;

    public float Duration { get; }
    public float SpeedMultiplier { get; }

    /// <summary>创建技能时读取冲锋倍率和关联飞行器的持续时间。</summary>
    public PushSkill(UnitLogicBase unitLogic, SkillCfg skillCfg)
        : base(unitLogic, skillCfg)
    {
        FlyObjectCfg flyObjectCfg = skillCfg != null
            ? FlyObjectCfgConfig.Ins.SearchById(skillCfg.flyObjectId)
            : null;
        Duration = flyObjectCfg != null ? Mathf.Max(0f, flyObjectCfg.liveTime) : 0f;
        SpeedMultiplier = ReadSpeedMultiplier(skillCfg);
    }

    /// <summary>解析技能表中的正数倍率，旧表留空或配置无效时沿用原速度。</summary>
    private static float ReadSpeedMultiplier(SkillCfg cfg)
    {
        if (string.IsNullOrWhiteSpace(cfg?.skillParam))
            return DefaultSpeedMultiplier;

        if (float.TryParse(cfg.skillParam, NumberStyles.Float, CultureInfo.InvariantCulture, out float multiplier)
            && multiplier > 0f && !float.IsInfinity(multiplier))
            return multiplier;

        Debug.LogWarning($"冲锋技能 {cfg.id} 的 skillParam 应为正数，已使用默认倍率 {DefaultSpeedMultiplier}。");
        return DefaultSpeedMultiplier;
    }

    /// <summary>冲锋只能锁定存活的敌方非城墙单位。</summary>
    public override bool CanUseWithTarget(UnitLogicBase target)
    {
        return target != null
            && !target.IsDead
            && target.CampType != UnitLogic.CampType
            && target.UnitType != EUnitType.Wall;
    }

    /// <summary>进入冲锋状态并启动随身伤害。</summary>
    public override void OnSkillDoEffect(UnitLogicBase target, List<int> resultUnitIndexList)
    {
        if (UnitLogic == null || UnitLogic.IsDead)
        {
            return;
        }

        if (target != null && !target.IsDead
            && (target.CampType == UnitLogic.CampType || target.UnitType == EUnitType.Wall))
        {
            return;
        }

        if (!CanUseWithTarget(target))
        {
            target = null;
        }

        UnitLogic.StateMachine.ChangeState(EStateTyep.Push, this, target);
        StartPushDamage(target);
    }

    /// <summary>按锁定目标或当前朝向计算水平冲锋方向。</summary>
    public Vector3 GetChargeDirection(UnitLogicBase lockedTarget)
    {
        Vector3 direction = lockedTarget != null
            ? lockedTarget.GetClosestPoint(UnitLogic.CurPos) - UnitLogic.CurPos
            : UnitLogic.TargetForward;
        direction.y = 0f;
        if (direction.sqrMagnitude <= 0.0001f)
        {
            direction = UnitLogic.TargetForward;
            direction.y = 0f;
        }

        return direction.sqrMagnitude <= 0.0001f
            ? Vector3.forward
            : direction.normalized;
    }

    /// <summary>用关联的范围飞行器处理冲锋途中的伤害。</summary>
    private void StartPushDamage(UnitLogicBase lockedTarget)
    {
        if (SkillCfg == null || SkillCfg.flyObjectId <= 0 || UnitLogic == null || UnitLogic.IsDead)
        {
            return;
        }

        FlyObjectCfg flyObjectCfg = FlyObjectCfgConfig.Ins.SearchById(SkillCfg.flyObjectId);
        if (flyObjectCfg == null || flyObjectCfg.flyType != "aroundArea")
        {
            Debug.LogError($"Push skill requires an aroundArea fly object. SkillId={SkillCfg.id}, FlyObjectCfgId={SkillCfg.flyObjectId}");
            return;
        }

        FlyObjectFactory.CreateFlyObjectLogic(
            SkillCfg.flyObjectId,
            UnitLogic.CurPos,
            lockedTarget != null ? lockedTarget.CurPos : UnitLogic.CurPos,
            UnitLogic,
            TargetList,
            lockedTarget,
            this,
            GetAttackDamageSnapshot());
    }

}
