public class ParalysisBuffLogic : BuffLogicBase
{
    public ParalysisBuffLogic(UnitLogicBase unitLogic, BuffLogicMachine buffLogicMachine, int cfgId) : base(unitLogic, buffLogicMachine, cfgId)
    {
    }

    public override void Enter()
    {
        mUnitLogic.ChangeLogicRatio(BuffCfg.value);
        if (mUnitLogic.UnitView != null)
        {
            mUnitLogic.UnitView.ParalysisComp.SetParalysis(mUnitLogic.LogicRatio);
        }
    }

    public override void Exit()
    {
        mUnitLogic.ChangeLogicRatio(-BuffCfg.value);
        if (mUnitLogic.UnitView != null)
        {
            mUnitLogic.UnitView.ParalysisComp.ExitParalysis(mUnitLogic.LogicRatio);
        }
    }
}
