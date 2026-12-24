using UnityEngine;

/// <summary>处理麻痹和锁定。感电状态的电弧与状态共用生命周期。</summary>
public class ParalysisBuffLogic : BuffLogicBase
{
    private GameObject electricEffect;
    private bool IsElectric => BuffCfg.buffParam == "感电";

    /// <summary>绑定本次命中的目标与麻痹配置。</summary>
    public ParalysisBuffLogic(UnitLogicBase unitLogic, BuffLogicMachine buffLogicMachine, int cfgId) : base(unitLogic, buffLogicMachine, cfgId)
    {
    }

    /// <summary>完全感电时压住加速效果，其他麻痹仍按原有倍率叠加。</summary>
    public override void Enter()
    {
        if (IsElectric && BuffCfg.value <= -1f)
            mUnitLogic.SetElectrocuted(true);
        else
            mUnitLogic.ChangeLogicRatio(BuffCfg.value);
        if (mUnitLogic.UnitView != null)
        {
            mUnitLogic.UnitView.ParalysisComp.SetParalysis(mUnitLogic.LogicRatio);
        }
    }

    /// <summary>感电持续到最后一次命中计时结束，避免固定时长特效提前消失。</summary>
    public override void PlayEnterEffect()
    {
        if (!IsElectric)
        {
            base.PlayEnterEffect();
            return;
        }
        UnitView view = mUnitLogic.UnitView;
        if (view == null || string.IsNullOrWhiteSpace(BuffCfg.enterBuffEff))
            return;

        electricEffect = UnitViewFactory.CreateGob(BuffCfg.enterBuffEff, view.transform.position, Vector3.forward);
        Transform arc = electricEffect.transform;
        arc.SetParent(view.transform, false);
        arc.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
        arc.localScale = Vector3.one * Mathf.Clamp(mUnitLogic.Prop.Radius, 1f, 2.5f);
    }

    /// <summary>到期、死亡或清场时摘下电弧归还对象池，再恢复当前有效速度。</summary>
    public override void Exit()
    {
        if (electricEffect != null)
        {
            electricEffect.transform.SetParent(null, false);
            UnitViewFactory.RemoveGob(BuffCfg.enterBuffEff, electricEffect);
            electricEffect = null;
        }
        if (IsElectric && BuffCfg.value <= -1f)
            mUnitLogic.SetElectrocuted(false);
        else
            mUnitLogic.ChangeLogicRatio(-BuffCfg.value);
        if (mUnitLogic.UnitView != null)
        {
            mUnitLogic.UnitView.ParalysisComp.ExitParalysis(mUnitLogic.LogicRatio);
        }
    }
}
