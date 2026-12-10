public class IceBuffLogic : BuffLogicBase
{
    public IceBuffLogic(UnitLogicBase unitLoigc, BuffLogicMachine buffLogicMachie, int cfgId) : base(unitLoigc, buffLogicMachie, cfgId)
    {
    }

    public override void Enter()
    {
        mUnitLogic.ChangeLogicRatio(BuffCfg.value);
        if (mUnitLogic.UnitView != null)
        {
            mUnitLogic.UnitView.FreezeComp.SetFreeze(mUnitLogic.LogicRatio);
        }
    }

    public override void Exit()
    {
        mUnitLogic.ChangeLogicRatio(-BuffCfg.value);
        if (mUnitLogic.UnitView != null)
        {
            mUnitLogic.UnitView.FreezeComp.ExitFreeze(mUnitLogic.LogicRatio);
        }
    }
}
