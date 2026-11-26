using UnityEngine;

public static class BattleLogicDamageTools
{
    public static void DoDamage(UnitLogicBase atkUnit, UnitLogicBase beAtkedUnit, int finalDamage, int beAtkedUid, string dieTyp, Vector3 beHitPoint)
    {
        if (beAtkedUnit == null || (atkUnit != null && atkUnit.CampType == beAtkedUnit.CampType))
        {
            return;
        }

        // uid 涓轰簡unitlogicbase鍙兘浼氳鏇挎崲
        if (beAtkedUnit.UId == beAtkedUid)
        {
            bool wasAlive = !beAtkedUnit.IsDead;
            int hpBeforeDamage = beAtkedUnit.Prop.Hp;
            int counterDamage = beAtkedUnit.ChangeHp(finalDamage, dieTyp, beHitPoint);
            int actualDamage = Mathf.Max(0, hpBeforeDamage - beAtkedUnit.Prop.Hp);
            BattleScoreManager.Instance.AddDamageScore(actualDamage, beAtkedUnit.UnitType);
            if (atkUnit != null && atkUnit.PlayerInfo != null && actualDamage > 0)
            {
                int score = beAtkedUnit.UnitType == EUnitType.Wall ? actualDamage : actualDamage * 10;
                atkUnit.PlayerInfo.AddSharedScore(score);
            }
            if (beAtkedUnit.UnitType == EUnitType.Wall)
            {
                BattlePanel.Instance?.RefreshCityHp();
            }
            else if (UnitFactory.IsHero(beAtkedUnit.SoliderCfg.id))
            {
                BattleHUDPanel.Instance?.RefreshHeroHp(beAtkedUnit);
            }
            if (wasAlive && beAtkedUnit.IsDead)
            {
                BattleScoreManager.Instance.AddVictoryPoint(1);
                if (atkUnit != null && atkUnit.PlayerInfo != null)
                {
                    atkUnit.AddHeroKillExperience();
                    atkUnit.PlayerInfo.AddKillCount();
                    atkUnit.PlayerInfo.AddVictoryPoint(1);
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
        // 鏀诲煄鍣?鑻遍泟涓嶅弬涓庡父瑙勫叺绉嶅厠鍒?        if (atkType == 0 || beAtkType == 0) return false;
        if (atkType == 11 || beAtkType == 11) return false;
        if (atkType == 101 || beAtkType == 101) return false;

        if (atkType == 1 && beAtkType == 2) return true; // 鍒€鍏嬫灙
        if (atkType == 2 && beAtkType == 3) return true; // 鏋厠楠?        if (atkType == 3 && beAtkType == 1) return true; // 楠戝厠鍒€
        if (atkType == 101) return true;
        if (atkType == 11 && beAtkType == 1001) return true; // 鏀诲煄 鍏?澧?
        return false;
    }

}
