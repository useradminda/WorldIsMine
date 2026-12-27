using System.Collections.Generic;
public class BuffLogicMachine
{
    private List<BuffLogicBase> buffList = new List<BuffLogicBase>();

    public bool HasBuffType(BuffDefine.EBuffType buffType)
    {
        for (int i = 0; i < buffList.Count; i++)
        {
            if (buffList[i].IsType(buffType))
            {
                return true;
            }
        }

        return false;
    }

    public bool HasBuffId(int buffCfgId)
    {
        for (int i = 0; i < buffList.Count; i++)
        {
            if (buffList[i].CfgId == buffCfgId)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>同一状态的多段命中直接刷新计时，避免重复分配逻辑对象和挂载特效。</summary>
    public bool AddBuff(UnitLogicBase unit, int buffCfgId, float duration = -1f, UnitLogicBase source = null, bool secondaryElectric = false)
    {
        for (int i = 0; i < buffList.Count; i++)
        {
            if (buffList[i].CfgId == buffCfgId)
            {
                if (secondaryElectric && buffList[i] is ParalysisBuffLogic electric)
                    electric.MarkSecondary();
                if (buffList[i] is TauntBuffLogic taunt)
                {
                    if (!TauntBuffLogic.CanApply(unit, source))
                        return false;
                    taunt.SetSource(source);
                }
                buffList[i].Refresh(duration);
                return true;
            }
        }

        BuffLogicBase buffLogic = BuffLogicFactory.Create(buffCfgId, unit, this, source);
        if (buffLogic == null)
            return false;
        if (secondaryElectric && buffLogic is ParalysisBuffLogic secondary)
            secondary.MarkSecondary();
        buffList.Add(buffLogic);
        buffLogic.Refresh(duration);
        buffLogic.Enter();
        buffLogic.PlayEnterEffect();
        return true;
    }

    public bool ReplaceBuff(BuffLogicBase buffLogic, float duration = -1f)
    {
        if (buffLogic == null)
        {
            return false;
        }

        for (int i = buffList.Count - 1; i >= 0; i--)
        {
            if (buffList[i].CfgId != buffLogic.CfgId)
            {
                continue;
            }

            BuffLogicBase oldBuff = buffList[i];
            buffList.RemoveAt(i);
            oldBuff.Exit();
        }

        buffList.Add(buffLogic);
        buffLogic.Refresh(duration);
        buffLogic.Enter();
        buffLogic.PlayEnterEffect();
        return true;
    }

    public void ExitBuff(BuffLogicBase buffLogic)
    {
        if (buffLogic == null || !buffList.Contains(buffLogic))
        {
            return;
        }

        buffList.Remove(buffLogic);
        buffLogic.Exit();
    }

    /// <summary>推进状态计时，自然到期时先结算效果，再移除并清理状态。</summary>
    public void UpdateBuffMachine(float dt)
    {
        for (int i = buffList.Count - 1; i >= 0; i--)
        {
            BuffLogicBase buffLogic = buffList[i];
            buffLogic.Update(dt);
            if (buffLogic.IsTimeFlow && buffLogic.RemainTIme <= 0)
            {
                buffLogic.Expire();
                buffList.RemoveAt(i);
                buffLogic.Exit();
            }
        }
    }

    public bool TryPreventDeath()
    {
        for (int i = buffList.Count - 1; i >= 0; i--)
        {
            BuffLogicBase buffLogic = buffList[i];
            if (!buffLogic.TryPreventDeath())
            {
                continue;
            }

            buffList.RemoveAt(i);
            buffLogic.Exit();
            return true;
        }

        return false;
    }

    public void ModifyDamage(ref int damage)
    {
        for (int i = buffList.Count - 1; i >= 0; i--)
        {
            buffList[i].ModifyDamage(ref damage);
        }
    }

    public int RecordDamage(int damage, bool isAttack)
    {
        int counterDamage = 0;
        for (int i = buffList.Count - 1; i >= 0; i--)
        {
            int currentCounterDamage = buffList[i].RecordDamage(damage, isAttack);
            if (currentCounterDamage <= 0)
            {
                continue;
            }

            if (int.MaxValue - counterDamage < currentCounterDamage)
            {
                counterDamage = int.MaxValue;
            }
            else
            {
                counterDamage += currentCounterDamage;
            }
        }

        return counterDamage;
    }

    public void Die()
    {
        for (int i = buffList.Count - 1; i >= 0; i--)
        {
            BuffLogicBase buffLogic = buffList[i];
            buffList.RemoveAt(i);
            buffLogic.Exit();
        }
        buffList.Clear();
    }

}
