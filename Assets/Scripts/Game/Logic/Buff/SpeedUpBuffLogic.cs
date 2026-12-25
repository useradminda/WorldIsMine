using UnityEngine;

/// <summary>处理单位加速，并让周身特效随同一加速状态续时和回收。</summary>
public class SpeedUpBuffLogic : BuffLogicBase
{
    private GameObject aura;

    /// <summary>绑定加速状态的作用单位与配置。</summary>
    public SpeedUpBuffLogic(UnitLogicBase unitLogic, BuffLogicMachine buffLogicMachine, int cfgId)
        : base(unitLogic, buffLogicMachine, cfgId)
    {
    }

    /// <summary>首次生效时提高逻辑速率并同步动画速度。</summary>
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

    /// <summary>周身金光只挂载一次，由状态退出时回收，避免续时后原计时器提前关闭特效。</summary>
    public override void PlayEnterEffect()
    {
        var view = mUnitLogic.UnitView;
        if (string.IsNullOrWhiteSpace(BuffCfg.enterBuffEff) || view == null)
            return;

        aura = UnitViewFactory.CreateGob(BuffCfg.enterBuffEff, view.transform.position, view.transform.forward);
        aura.transform.SetParent(view.transform, false);
        aura.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
    }

    /// <summary>状态结束、死亡或清场时归还周身特效并还原速度。</summary>
    public override void Exit()
    {
        if (aura != null)
        {
            aura.transform.SetParent(null, false);
            UnitViewFactory.RemoveGob(BuffCfg.enterBuffEff, aura);
            aura = null;
        }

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
