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

    /// <summary>以成长后的常驻攻击力计算临时加成，避免多个增益相互放大。</summary>
    public override void Enter()
    {
        if (mUnitLogic.SoliderCfg == null)
        {
            attackValue = 0;
            return;
        }

        attackValue = Mathf.RoundToInt(
            mUnitLogic.PermanentAttack * BuffCfg.value);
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
