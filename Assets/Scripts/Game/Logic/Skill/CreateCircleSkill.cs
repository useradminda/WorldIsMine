using System.Collections.Generic;

public class CreateCircleSkill : SkillLogicBase
{
    public CreateCircleSkill(UnitLogicBase unitLogic, SkillCfg skillCfg)
        : base(unitLogic, skillCfg)
    {
    }

    public override void OnSkillDoEffect(UnitLogicBase target, List<int> resultUnitIndexList)
    {
        if (UnitLogic == null || UnitLogic.IsDead)
        {
            return;
        }

        ApplyBuffs(UnitLogic);
        FlyObjectFactory.CreateFlyObjectLogic(
            SkillCfg.flyObjectId,
            UnitLogic.CurPos,
            UnitLogic.CurPos,
            UnitLogic,
            null,
            target,
            this,
            GetAttackDamageSnapshot());
    }
}
