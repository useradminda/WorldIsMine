/// <summary>武将受到致命伤害时保留一点生命，并可在不死状态自然结束时将后续免疫伤害转为治疗。</summary>
public class LastStandBuffLogic : BuffLogicBase
{
    private bool triggered;
    private long preventedDamage;

    /// <summary>绑定本次不死状态所属的武将与配置。</summary>
    public LastStandBuffLogic(
        UnitLogicBase unitLogic,
        BuffLogicMachine buffLogicMachine,
        int cfgId)
        : base(unitLogic, buffLogicMachine, cfgId)
    {
    }

    /// <summary>开始本轮不死保护，等待首次致命伤害。</summary>
    public override void Enter()
    {
        triggered = false;
        preventedDamage = 0;
    }

    /// <summary>首次致命伤害只负责锁血，后续命中的伤害在归零前计入治疗基数。</summary>
    public override void ModifyDamage(ref int damage)
    {
        if (damage >= 0 || mUnitLogic == null || mUnitLogic.IsDead ||
            mUnitLogic.UnitType != EUnitType.Solider ||
            mUnitLogic.SoliderCfg == null ||
            !UnitFactory.IsHero(mUnitLogic.SoliderCfg.id))
        {
            return;
        }

        if (triggered)
        {
            if (BuffCfg.value > 0f)
                preventedDamage -= (long)damage;

            damage = 0;
            return;
        }

        int hpAfterDamage = mUnitLogic.Prop.Hp + damage;
        if (hpAfterDamage <= 1)
        {
            damage = 1 - mUnitLogic.Prop.Hp;
            triggered = true;
        }
    }

    /// <summary>在保护移除前一次性回血，仅实际恢复生命时刷新血条并允许播放到期特效。</summary>
    protected override bool OnExpire()
    {
        if (preventedDamage == 0 || mUnitLogic.IsDead)
            return false;

        UnitProp prop = mUnitLogic.Prop;
        int missingHp = prop.MaxHp - prop.Hp;
        double healing = System.Math.Round(preventedDamage * (double)BuffCfg.value, System.MidpointRounding.AwayFromZero);
        int restoredHp = (int)System.Math.Min(missingHp, healing);
        if (restoredHp <= 0)
            return false;

        prop.ChangeHp(restoredHp);
        BattleHUDPanel.Instance?.RefreshHeroHp(mUnitLogic);
        return true;
    }

    /// <summary>清除本轮记录，死亡、替换和重开时均不补发治疗。</summary>
    public override void Exit()
    {
        preventedDamage = 0;
        triggered = false;
    }
}
