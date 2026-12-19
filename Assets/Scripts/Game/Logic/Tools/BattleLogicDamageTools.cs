using UnityEngine;

public static class BattleLogicDamageTools
{
    /// <summary>结算伤害、击杀和反伤，仅在目标首次死亡时记录击杀。</summary>
    public static void DoDamage(UnitLogicBase atkUnit, UnitLogicBase beAtkedUnit, int finalDamage, int beAtkedUid, string dieTyp, Vector3 beHitPoint)
    {
        if (beAtkedUnit == null || (atkUnit != null && atkUnit.CampType == beAtkedUnit.CampType))
        {
            return;
        }

        if (beAtkedUnit.UId == beAtkedUid)
        {
            bool wasAlive = !beAtkedUnit.IsDead;
            int hpBeforeDamage = beAtkedUnit.Prop.Hp;
            int counterDamage = beAtkedUnit.ChangeHp(finalDamage, dieTyp, beHitPoint);
            int actualDamage = Mathf.Max(0, hpBeforeDamage - beAtkedUnit.Prop.Hp);
            bool isWall = beAtkedUnit.UnitType == EUnitType.Wall;
            bool isHero = !isWall && UnitFactory.IsHero(beAtkedUnit.SoliderCfg.id);
            BattleScoreManager.Instance.AddDamageScore(actualDamage, beAtkedUnit.UnitType);
            if (atkUnit != null && atkUnit.PlayerInfo != null && actualDamage > 0)
            {
                int score = isWall ? actualDamage : actualDamage * 10;
                atkUnit.PlayerInfo.AddSharedScore(score);
            }
            if (isWall)
            {
                BattlePanel.Instance?.RefreshCityHp();
            }
            else if (isHero)
            {
                BattleHUDPanel.Instance?.RefreshHeroHp(beAtkedUnit);
            }
            if (wasAlive && beAtkedUnit.IsDead)
            {
                if (atkUnit != null && atkUnit.PlayerInfo != null)
                {
                    atkUnit.RecordHeroKill(isWall, isHero);
                    atkUnit.PlayerInfo.AddKillCount();
                }
            }

            if (counterDamage > 0 && !beAtkedUnit.IsDead && atkUnit != null && !atkUnit.IsDead)
            {
                DoDamage(beAtkedUnit, atkUnit, -counterDamage, atkUnit.UId, string.Empty, beAtkedUnit.CurPos);
            }
        }
    }

    public static int CalcFinalDamage(int atkType, int beAtkType, int baseDamage, float restrainValue)
    {
        if (IsRestrain(atkType, beAtkType))
        {
            return Mathf.RoundToInt(baseDamage * restrainValue);
        }
        return baseDamage;
    }

    public static bool IsRestrain(int atkType, int beAtkType)
    {

        if (atkType == 11 || beAtkType == 11) return false;
        if (atkType == 101 || beAtkType == 101) return false;

        if (atkType == 1 && beAtkType == 2) return true;
        if (atkType == 2 && beAtkType == 3) return true;
        if (atkType == 101) return true;
        if (atkType == 11 && beAtkType == 1001) return true;
        return false;
    }

}
