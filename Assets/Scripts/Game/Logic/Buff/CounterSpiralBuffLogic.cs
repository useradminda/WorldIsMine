using System.Collections.Generic;
using UnityEngine;

public class CounterSpiralBuffLogic : BuffLogicBase
{
    private const int DefaultAttackCountToTrigger = 5;
    private int receivedAttackCount;
    private int accumulatedDamage;
    private int attackCountToTrigger = DefaultAttackCountToTrigger;

    public CounterSpiralBuffLogic(
        UnitLogicBase unitLogic,
        BuffLogicMachine buffLogicMachine,
        int cfgId)
        : base(unitLogic, buffLogicMachine, cfgId)
    {
    }

    public override void Enter()
    {
        receivedAttackCount = 0;
        accumulatedDamage = 0;
        attackCountToTrigger = GetAttackCountToTrigger();
    }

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
        PlayTriggerEffect();
        DealCounterDamage(Mathf.Max(0, counterDamage));
        return 0;
    }

    public override void Exit()
    {
        receivedAttackCount = 0;
        accumulatedDamage = 0;
    }

    private float GetCounterDamageRate()
    {
        return BuffCfg == null ? 0f : Mathf.Max(0f, BuffCfg.value);
    }

    private int GetAttackCountToTrigger()
    {
        if (BuffCfg != null && int.TryParse(BuffCfg.buffParam, out int configuredCount)
            && configuredCount > 0)
        {
            return configuredCount;
        }

        return DefaultAttackCountToTrigger;
    }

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

    private void DealCounterDamage(int counterDamage)
    {
        float counterRadius = GetCounterDamageRadius();
        if (counterDamage <= 0 || counterRadius <= 0f)
        {
            return;
        }

        ECampType enemyCamp = mUnitLogic.CampType == ECampType.Red ? ECampType.Blue : ECampType.Red;
        List<UnitLogicBase> enemyUnits = UnitManager.Instance.GetCampUnitList(enemyCamp);
        float counterRadiusSqr = counterRadius * counterRadius;
        for (int i = 0; i < enemyUnits.Count; i++)
        {
            UnitLogicBase target = enemyUnits[i];
            if (target == null || target.IsDead)
            {
                continue;
            }

            Vector3 offset = target.CurPos - mUnitLogic.CurPos;
            offset.y = 0f;
            if (offset.sqrMagnitude > counterRadiusSqr)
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
        }
    }
}
