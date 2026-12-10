using System.Collections.Generic;

public class KnightChargeSkill : SkillLogicBase
{
    private readonly HashSet<int> damagedUnitIds = new HashSet<int>();

    public KnightChargeSkill(UnitLogicBase unitLogic, SkillCfg skillCfg)
        : base(unitLogic, skillCfg)
    {
    }

    public bool ApplyChargeDamage(List<UnitLogicBase> targets)
    {
        if (UnitLogic == null || UnitLogic.IsDead || SkillCfg == null || targets == null || targets.Count == 0)
        {
            return false;
        }

        damagedUnitIds.Clear();
        int attackDamage = GetAttackDamageSnapshot();
        bool hitAnyTarget = false;
        for (int i = 0; i < targets.Count; i++)
        {
            UnitLogicBase target = targets[i];
            if (target == null || target.IsDead || target.CampType == UnitLogic.CampType || !damagedUnitIds.Add(target.UId))
            {
                continue;
            }

            BattleLogicDamageTools.DoDamage(
                UnitLogic,
                target,
                GetFinalDamage(attackDamage, target),
                target.UId,
                SkillCfg.dieType,
                target.CurPos);
            ApplyBuffs(target);
            hitAnyTarget = true;
        }

        return hitAnyTarget;
    }
}
