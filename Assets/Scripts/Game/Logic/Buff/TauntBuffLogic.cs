using UnityEngine;

/// <summary>反击命中后锁定本次出场的嘲讽来源，统一管理换目标和头顶标记的生命周期。</summary>
public sealed class TauntBuffLogic : BuffLogicBase
{
    private UnitLogicBase source;
    private int sourceUid;
    private StateMachine sourceLife;
    private bool targetChanged;
    private GameObject marker;

    // 复活会重建状态机，复用会更换编号，两者都不能让上一次的嘲讽重新生效。
    public UnitLogicBase Source => !source.IsDead && source.UId == sourceUid
        && source.StateMachine == sourceLife ? source : null;

    /// <summary>保存首次反击的来源，在状态正式进入后切换目标。</summary>
    public TauntBuffLogic(UnitLogicBase unit, BuffLogicMachine machine, int id, UnitLogicBase attacker)
        : base(unit, machine, id)
    {
        source = attacker;
    }

    /// <summary>限制嘲讽只能由存活敌军施加给非建筑单位。</summary>
    public static bool CanApply(UnitLogicBase unit, UnitLogicBase attacker)
    {
        return attacker != null && !attacker.IsDead && !unit.IsDead
            && unit.UnitType == EUnitType.Solider && attacker.CampType != unit.CampType;
    }

    /// <summary>同一受击者只保留一个嘲讽标记。</summary>
    public override void Enter()
    {
        if (mUnitLogic.Taunt != null)
            mBuffLogicMachie.ExitBuff(mUnitLogic.Taunt);
        SetSource(source);
        mUnitLogic.Taunt = this;
    }

    /// <summary>后一次命中的来源优先，同一来源续时不会打断当前攻击。</summary>
    public void SetSource(UnitLogicBase attacker)
    {
        targetChanged |= mUnitLogic.SearchTarget != attacker;
        source = attacker;
        sourceUid = attacker.UId;
        sourceLife = attacker.StateMachine;
        mUnitLogic.SetSearchTarget(attacker);
    }

    /// <summary>换目标时清理旧普攻和弓兵占位，已起手的技能继续执行。</summary>
    public void PrepareState()
    {
        if (Source == null)
        {
            mBuffLogicMachie.ExitBuff(this);
            return;
        }
        if (!targetChanged)
            return;

        targetChanged = false;
        var machine = mUnitLogic.StateMachine;
        var state = machine.GetCurrentState();
        if (state is AttackState || state is ArcherAttackState || state is ArcherPositionState)
            machine.ChangeState(EStateTyep.Move);
    }

    /// <summary>从对象池取出朝向镜头的怒面标记，按单位体型设置高度。</summary>
    public override void PlayEnterEffect()
    {
        var view = mUnitLogic.UnitView;
        if (view == null || string.IsNullOrWhiteSpace(BuffCfg.enterBuffEff))
            return;
        marker = UnitViewFactory.CreateGob(BuffCfg.enterBuffEff, view.transform.position, Vector3.forward);
        var icon = marker.transform;
        icon.SetParent(view.transform, false);
        float size = Mathf.Clamp(mUnitLogic.Prop.Radius, 1f, 3f);
        icon.SetLocalPositionAndRotation(Vector3.up * (2.1f + size * 1.65f), Quaternion.identity);
        icon.localScale = Vector3.one * (1.65f + size * 0.4f);
    }

    /// <summary>来源失效、到期、死亡或清场时恢复正常索敌，归还特效。</summary>
    public override void Exit()
    {
        mUnitLogic.Taunt = null;
        if (mUnitLogic.RawSearchTarget == source)
            mUnitLogic.SetSearchTarget(null);
        if (marker != null)
        {
            marker.transform.SetParent(null, false);
            UnitViewFactory.RemoveGob(BuffCfg.enterBuffEff, marker);
            marker = null;
        }
    }
}
