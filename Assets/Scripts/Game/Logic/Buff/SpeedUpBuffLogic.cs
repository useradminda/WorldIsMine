/// <summary>
/// 加速 Buff，按配置值调整单位的逻辑速度倍率。
/// </summary>
public class SpeedUpBuffLogic : BuffLogicBase
{
    public SpeedUpBuffLogic(UnitLogicBase unitLogic, BuffLogicMachine buffLogicMachine, int cfgId)
        : base(unitLogic, buffLogicMachine, cfgId)
    {
    }

    /// <summary>提高移动速度。Buff 4 生效时播放金色闪烁。</summary>
    public override void Enter()
    {
        mUnitLogic.ChangeLogicRatio(BuffCfg.value);
        if (mUnitLogic.UnitView != null)
        {
            mUnitLogic.UnitView.ActionFlowComponent.SetAnimationSpeed(mUnitLogic.LogicRatio);
        }

        if (CfgId == 4)
        {
            mUnitLogic.RefreshBuffColorBlink();
        }
    }

    /// <summary>移除加速效果，并在 Buff 4 结束且没有 Buff 2 时停止闪烁。</summary>
    public override void Exit()
    {
        mUnitLogic.ChangeLogicRatio(-BuffCfg.value);
        if (mUnitLogic.UnitView != null)
        {
            mUnitLogic.UnitView.ActionFlowComponent.SetAnimationSpeed(mUnitLogic.LogicRatio);
        }

        if (CfgId == 4)
        {
            mUnitLogic.RefreshBuffColorBlink();
        }
    }
}
