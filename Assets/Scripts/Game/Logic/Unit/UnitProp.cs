using Unity.Mathematics;

/// <summary>记录单位本次出场的常驻战斗属性和当前生命，成长变化在下次出场时生效。</summary>
public class UnitProp
{
    public float Radius { get; }
    public float MaxSpeed { get; }
    public float PermanentAttack { get; }
    public float SkillPower { get; }

    private int hp;
    public int Hp => hp;
    private int maxHp;
    public int MaxHp => maxHp;

    /// <summary>创建或复活时复制常驻数值，本次出场的伤害、治疗和临时状态不写回养成记录。</summary>
    public UnitProp(SoliderCfg cfg, HeroProgress growth)
    {
        Radius = cfg.radius;
        MaxSpeed = growth?.MoveSpeed ?? cfg.moveSpeed;
        PermanentAttack = growth?.Attack ?? cfg.atk;
        SkillPower = growth?.SkillPower ?? 0f;
        maxHp = growth?.MaxHp ?? cfg.hp;
        hp = maxHp;
    }

    /// <summary>调整生命上限，清场时将旧单位生命归零。</summary>
    public void SetMaxHp(int value, bool restoreCurrentHp)
    {
        maxHp = math.max(0, value);
        if (restoreCurrentHp)
        {
            hp = maxHp;
        }
        else
        {
            hp = math.min(hp, maxHp);
        }
    }

    /// <summary>结算本次受到的伤害或治疗。</summary>
    public void ChangeHp(int value)
    {
        hp += value;
        hp = math.max(0, hp);
    }

    /// <summary>免死时按本次出场的生命上限恢复血量。</summary>
    public void RestoreMaxHpPercent(float percent)
    {
        int restoreHp = math.max(1, (int)math.ceil(maxHp * math.max(0f, percent)));
        hp = math.min(maxHp, math.max(hp, restoreHp));
    }
}
