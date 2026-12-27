using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

/// <summary>驱动冲锋技能，按配置分别计算移速提供的攻击倍率和自身生命上限提供的附加伤害。</summary>
public class PushSkill : SkillLogicBase
{
    private const float DefaultSpeedMultiplier = 1.5f;
    private readonly float damageRatePerSpeed;
    private readonly float maxHpDamageRate;

    public float Duration { get; }
    public float SpeedMultiplier { get; }

    /// <summary>创建技能时读取冲锋参数和关联飞行器的持续时间。</summary>
    public PushSkill(UnitLogicBase unitLogic, SkillCfg skillCfg)
        : base(unitLogic, skillCfg)
    {
        FlyObjectCfg flyObjectCfg = skillCfg != null
            ? FlyObjectCfgConfig.Ins.SearchById(skillCfg.flyObjectId)
            : null;
        Duration = flyObjectCfg != null ? Mathf.Max(0f, flyObjectCfg.liveTime) : 0f;
        (SpeedMultiplier, damageRatePerSpeed, maxHpDamageRate) = ReadChargeParameters(skillCfg);
    }

    /// <summary>依次读取冲锋速度倍率、每点速度增加的攻击倍率和自身最大生命值系数，旧配置省略的末尾参数按零处理。</summary>
    private static (float speed, float damagePerSpeed, float maxHpRate) ReadChargeParameters(SkillCfg cfg)
    {
        if (string.IsNullOrWhiteSpace(cfg?.skillParam))
            return (DefaultSpeedMultiplier, 0f, 0f);

        string[] parts = cfg.skillParam.Split(',');
        if (!TryReadChargeValue(parts[0], out float speed) || speed <= 0f)
        {
            Debug.LogWarning($"冲锋技能 {cfg.id} 速度倍率无效，沿用默认倍率 {DefaultSpeedMultiplier}，不附加额外伤害。");
            return (DefaultSpeedMultiplier, 0f, 0f);
        }
        float speedRate = 0f;
        float hpRate = 0f;
        if (parts.Length > 3
            || (parts.Length >= 2 && !TryReadChargeValue(parts[1], out speedRate))
            || (parts.Length == 3 && !TryReadChargeValue(parts[2], out hpRate)))
        {
            Debug.LogWarning($"冲锋技能 {cfg.id} 伤害参数无效，本次只使用速度倍率 {speed}。");
            return (speed, 0f, 0f);
        }
        return (speed, speedRate, hpRate);
    }

    /// <summary>按小数点格式解析有限的非负冲锋参数，避免受系统区域设置影响。</summary>
    private static bool TryReadChargeValue(string text, out float value)
    {
        return float.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && value >= 0f && !float.IsInfinity(value);
    }

    /// <summary>每段沿用施放时的攻击力，按当时的冲锋移速和自身生命上限计算加成，合计后取整。</summary>
    public override int GetTriggerDamage(int snapshotDamage, float attackAtCast)
    {
        if (damageRatePerSpeed <= 0f && maxHpDamageRate <= 0f)
            return base.GetTriggerDamage(snapshotDamage, attackAtCast);

        float rate = SkillCfg.skillDamageRate;
        if (damageRatePerSpeed > 0f)
        {
            // 与冲锋移动使用相同的速度属性，撞墙后实际位移为零仍保留当前移速加成。
            float chargeSpeed = UnitLogic.Agenter.saveMaxSpeed * SpeedMultiplier * UnitLogic.LogicRatio;
            rate += chargeSpeed * damageRatePerSpeed;
        }
        float damage = attackAtCast * rate;
        if (maxHpDamageRate > 0f)
            damage += UnitLogic.Prop.MaxHp * maxHpDamageRate;
        return Mathf.RoundToInt(Mathf.Max(0f, damage));
    }

    /// <summary>沿水平冲锋方向创建特效，并让冲击盾持续播放到飞行器结束。</summary>
    public override GameObject CreateAroundAreaEffect(
        FlyObjectCfg config, Vector3 position, Vector3 forward, UnitLogicBase target)
    {
        GameObject effect = base.CreateAroundAreaEffect(config, position, GetChargeDirection(target), target);
        if (effect.TryGetComponent<ChargeShield>(out var shield))
        {
            shield.Play(config.liveTime);
        }
        return effect;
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
