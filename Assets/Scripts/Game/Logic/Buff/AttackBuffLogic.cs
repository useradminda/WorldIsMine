using UnityEngine;

public class AttackBuffLogic : BuffLogicBase
{
    private int attackValue;

    public AttackBuffLogic(
        UnitLogicBase unitLogic,
        BuffLogicMachine buffLogicMachine,
        int cfgId)
        : base(unitLogic, buffLogicMachine, cfgId)
    {
    }

    public override void Enter()
    {
        if (mUnitLogic.SoliderCfg == null)
        {
            attackValue = 0;
            return;
        }

        attackValue = Mathf.RoundToInt(
            mUnitLogic.SoliderCfg.atk * BuffCfg.value);
        mUnitLogic.ChangeAttackBuffValue(attackValue);
        if (CfgId == 2)
        {
            mUnitLogic.RefreshBuffColorBlink();
        }
    }

    public override void Exit()
    {
        mUnitLogic.ChangeAttackBuffValue(-attackValue);
        if (CfgId == 2)
        {
            mUnitLogic.RefreshBuffColorBlink();
        }
        attackValue = 0;
    }
}
