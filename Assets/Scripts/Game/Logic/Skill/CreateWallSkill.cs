using System.Collections.Generic;
using UnityEngine;

public class CreateWallSkill : SkillLogicBase
{
    public CreateWallSkill(UnitLogicBase unitLogic, SkillCfg skillCfg)
        : base(unitLogic, skillCfg)
    {
    }

    public override void OnSkillDoEffect(UnitLogicBase target, List<int> resultUnitIndexList)
    {
        if (UnitLogic == null || UnitLogic.IsDead)
        {
            return;
        }
        FlyObjectFactory.CreateFlyObjectLogic(
            SkillCfg.flyObjectId,
            UnitLogic.CurPos,
            UnitLogic.CurPos,
            UnitLogic,
            null,
            target,
            this,
            0);
    }
}
