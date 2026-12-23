using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>管理同一玩家跨局共享的经验点和各武将独立的养成记录，供送礼、战斗和信息面板使用。</summary>
internal sealed class PlayerHeroGrowth
{
    private readonly Dictionary<int, HeroProgress> heroes = new Dictionary<int, HeroProgress>();
    public IReadOnlyDictionary<int, HeroProgress> Heroes { get; }
    public int Experience { get; private set; }

    /// <summary>玩家首次建档时就绑定所有阵营的武将，每条记录独立保存等级、星阶和碎片。</summary>
    internal PlayerHeroGrowth(ulong playerUid)
    {
        foreach (SoliderCfg config in SoliderCfgConfig.Ins.ConfigDataList)
        {
            if (!BattleDefine.IsHeroConfig(config)) continue;
            heroes.Add(config.id, new HeroProgress(playerUid, config));
        }
        Heroes = new System.Collections.ObjectModel.ReadOnlyDictionary<int, HeroProgress>(heroes);
    }

    /// <summary>发放玩家经验点，剩余经验可以用于名下任意武将。</summary>
    internal void AddExperience(int amount)
    {
        if (amount <= 0) return;
        Experience = (int)Math.Min(int.MaxValue, (long)Experience + amount);
    }

    /// <summary>只在达到当前消耗时扣除一次经验，并通知该武将刷新。</summary>
    internal bool TryLevelUp(int id)
    {
        if (!heroes.TryGetValue(id, out HeroProgress hero)) return false;
        int cost = hero.LevelCost;
        if (cost <= 0 || Experience < cost) return false;
        Experience -= cost;
        hero.AdvanceLevel();
        return true;
    }

    /// <summary>向指定武将发放重复召唤所得的碎片。</summary>
    internal void AddFragments(int id, int amount)
    {
        if (amount <= 0) return;
        if (!heroes.TryGetValue(id, out HeroProgress hero)) return;
        hero.SetFragments((int)Math.Min(int.MaxValue, (long)hero.Fragments + amount));
    }

    /// <summary>每次点亮一个星角，按下一阶配置扣除该武将的碎片，满星或不足时不扣除。</summary>
    internal bool TryStarUp(int id)
    {
        if (!heroes.TryGetValue(id, out HeroProgress hero)) return false;
        int cost = hero.CornerStarCost;
        if (cost <= 0 || hero.Fragments < cost) return false;
        hero.SetFragments(hero.Fragments - cost);
        hero.SetCornerStar(hero.CornerStar + 1);
        return true;
    }
}

/// <summary>记录单个武将的成长进度，按等级段及已解锁星阶累计属性，避免攻击时反复查表。</summary>
public sealed class HeroProgress
{
    private const int LevelsPerRow = 10;
    public ulong PlayerUid { get; }
    public int HeroCfgId => Config.id;
    public SoliderCfg Config { get; }
    public event Action Changed;
    public int Level { get; private set; }

    /// <summary>点亮五个星角组成一颗完整星。</summary>
    public const int CornersPerStar = 5;
    /// <summary>累计点亮的星角数，用于升星表、属性累计和逐角显示。</summary>
    public int CornerStar { get; private set; }
    /// <summary>完整星数，用于整星解锁条件，未点满的星角不计入。</summary>
    public int Star => CornerStar / CornersPerStar;

    public int Fragments { get; private set; }
    public int LevelCost { get; private set; }
    public int CornerStarCost { get; private set; }
    public int MaxHp { get; private set; }
    public float Attack { get; private set; }
    public float MoveSpeed { get; private set; }
    public float SkillPower { get; private set; }

    /// <summary>把一级零星记录绑定到唯一玩家和武将配置，与本局是否已召唤无关。</summary>
    internal HeroProgress(ulong playerUid, SoliderCfg config)
    {
        PlayerUid = playerUid;
        Config = config;
        Level = 1;
        CalculateAttributes();
    }

    /// <summary>扣费成功后提升一级，并通知场上的同名武将。</summary>
    internal void AdvanceLevel()
    {
        Level++;
        CalculateAttributes();
        Changed?.Invoke();
    }

    /// <summary>按升星表限制累计星角数，并刷新该武将的属性。</summary>
    internal void SetCornerStar(int cornerStar)
    {
        CornerStar = Mathf.Clamp(cornerStar, 0, StarUpCfgConfig.Ins.ConfigDataList.Count);
        CalculateAttributes();
        Changed?.Invoke();
    }

    /// <summary>记录当前武将未消耗的碎片。</summary>
    internal void SetFragments(int amount)
    {
        Fragments = amount;
    }

    /// <summary>一级使用基础属性，按目标等级每十级一行、每五级加攻。星阶逐行累加百分数后换算成倍率。</summary>
    private void CalculateAttributes()
    {
        int extraHp = 0, extraAttack = 0;
        foreach (LvlUpCfg row in LvlUpCfgConfig.Ins.ConfigDataList)
        {
            int start = (row.id - 1) * LevelsPerRow;
            int end = Math.Min(Level, start + LevelsPerRow);
            if (end <= start) continue;
            extraHp += (end - Math.Max(1, start)) * row.hpLvlUp;
            extraAttack += (end / 5 - start / 5) * row.atkLvlUpByFiveLvl;
        }
        LevelCost = LvlUpCfgConfig.Ins.SearchById(Level / LevelsPerRow + 1)?.needExp ?? 0;
        CornerStarCost = StarUpCfgConfig.Ins.SearchById(CornerStar + 1)?.needStar ?? 0;
        float hp = 0, attack = 0, speed = 0, skill = 0;
        foreach (StarUpCfg row in StarUpCfgConfig.Ins.ConfigDataList)
        {
            if (row.id > CornerStar) continue;
            hp += row.hpStarUp;
            attack += row.atkStarUp;
            speed += row.speedStarUp;
            skill += row.skillDamageStarUp;
        }
        // 整星奖励只累计当前配置已解锁的档位，和通用成长相加后统一换算。
        if (Star > 0)
        {
            foreach (HeroStarBonusCfg row in HeroStarBonusCfgConfig.Ins.ConfigDataList)
            {
                if (row.heroCfgId != HeroCfgId || row.star < 1 || row.star > Star) continue;
                hp += row.hpPct;
                attack += row.atkPct;
                speed += row.moveSpeedPct;
            }
        }
        // 常驻属性只由配置和养成进度决定，战斗单位在出场时复制这些值。
        MaxHp = Config.hp + extraHp + Mathf.RoundToInt(Config.hp * (hp / 100f));
        Attack = Config.atk + extraAttack + Config.atk * (attack / 100f);
        MoveSpeed = Config.moveSpeed * (1f + speed / 100f);
        SkillPower = skill / 100f;
    }
}
