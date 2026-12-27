using UnityEngine.Pool;
using UnityEngine;

/// <summary>在困兽之斗期间累计承伤，按受击次数反击，并向命中的存活敌军附加配置的状态。</summary>
public class CounterSpiralBuffLogic : BuffLogicBase
{
    private const int DefaultAttackCountToTrigger = 5;
    private const float OriginalSlashRadius = 10f;
    private int receivedAttackCount;
    private int accumulatedDamage;
    private int attackCountToTrigger = DefaultAttackCountToTrigger;
    private int hitBuffId;
    private float counterRadius;

    /// <summary>绑定施放者本次星级对应的反击配置。</summary>
    public CounterSpiralBuffLogic(
        UnitLogicBase unitLogic,
        BuffLogicMachine buffLogicMachine,
        int cfgId)
        : base(unitLogic, buffLogicMachine, cfgId)
    {
    }

    /// <summary>清空计数并解析“受击次数|命中状态编号”，兼容原表的纯次数写法。</summary>
    public override void Enter()
    {
        receivedAttackCount = 0;
        accumulatedDamage = 0;
        string[] values = (BuffCfg.buffParam ?? string.Empty).Split('|');
        attackCountToTrigger = int.TryParse(values[0], out int count) && count > 0
            ? count : DefaultAttackCountToTrigger;
        hitBuffId = values.Length > 1 && int.TryParse(values[1], out int id) ? id : 0;
        counterRadius = GetCounterDamageRadius();
    }

    /// <summary>达到门槛时按本轮累计承伤结算一次范围反击。</summary>
    public override int RecordDamage(int damage, bool isAttack)
    {
        if (!isAttack || mUnitLogic == null || mUnitLogic.IsDead)
        {
            return 0;
        }

        receivedAttackCount++;
        long currentDamage = damage < 0 ? -(long)damage : 0;
        long totalDamage = (long)accumulatedDamage + currentDamage;
        accumulatedDamage = totalDamage >= int.MaxValue ? int.MaxValue : (int)totalDamage;

        if (receivedAttackCount < attackCountToTrigger)
        {
            return 0;
        }

        int counterDamage = Mathf.RoundToInt(accumulatedDamage * GetCounterDamageRate());
        if (accumulatedDamage > 0)
        {
            counterDamage = Mathf.Max(1, counterDamage);
        }
        receivedAttackCount = 0;
        accumulatedDamage = 0;
        PlayTriggerEffect(counterRadius > 0f ? counterRadius / OriginalSlashRadius : 1f);
        DealCounterDamage(Mathf.Max(0, counterDamage));
        return 0;
    }

    /// <summary>结束时清空未结算的承伤记录。</summary>
    public override void Exit()
    {
        receivedAttackCount = 0;
        accumulatedDamage = 0;
    }

    /// <summary>读取本档承伤转化比例。</summary>
    private float GetCounterDamageRate()
    {
        return BuffCfg == null ? 0f : Mathf.Max(0f, BuffCfg.value);
    }

    /// <summary>从施放该状态的技能读取当前星级半径。</summary>
    private float GetCounterDamageRadius()
    {
        for (int skillIndex = 0; skillIndex < mUnitLogic.SkillList.Count; skillIndex++)
        {
            SkillCfg skillCfg = mUnitLogic.SkillList[skillIndex].SkillCfg;
            if (skillCfg.buffId == null)
            {
                continue;
            }

            for (int buffIndex = 0; buffIndex < skillCfg.buffId.Length; buffIndex++)
            {
                if (skillCfg.buffId[buffIndex] == CfgId)
                {
                    return Mathf.Max(0f, skillCfg.skillArea);
                }
            }
        }

        return 0f;
    }

    /// <summary>从战场网格取得本轮目标快照，伤害结算后只对存活单位施加命中状态。</summary>
    private void DealCounterDamage(int counterDamage)
    {
        if (counterDamage <= 0 || counterRadius <= 0f)
        {
            return;
        }

        using var lease = ListPool<UnitLogicBase>.Get(out var enemyUnits);
        MapCellManager.Instance.GetCounterTargets(mUnitLogic.CurPos, counterRadius, mUnitLogic.OtherCampTypeInt, enemyUnits);
        for (int i = 0; i < enemyUnits.Count; i++)
        {
            UnitLogicBase target = enemyUnits[i];
            if (target == null || target.IsDead)
            {
                continue;
            }

            BattleLogicDamageTools.DoDamage(
                mUnitLogic,
                target,
                -counterDamage,
                target.UId,
                string.Empty,
                target.CurPos);
            if (hitBuffId > 0 && !mUnitLogic.IsDead && !target.IsDead && target.UnitType == EUnitType.Solider)
                target.BuffLogicMachine.AddBuff(target, hitBuffId, source: mUnitLogic);
        }
    }
}
