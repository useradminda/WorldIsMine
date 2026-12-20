using UnityEngine;

public sealed class BattlePlayer
{

    public string AvatarAddress { get; private set; }

    internal PlayerHeroGrowth Growth { get; }
    public System.Collections.Generic.IReadOnlyDictionary<int, HeroProgress> Heroes => Growth.Heroes;
    public int ExperiencePoints => Growth.Experience;

    /// <summary>给玩家增加共享经验点，领取时不自动消耗或提升任何武将。</summary>
    public void AddExperiencePoints(int amount)
    {
        Growth.AddExperience(amount);
    }

    public ulong UId { get; private set; }

    public string Name { get; private set; }

    public int VictoryPoint { get; private set; }

    public int RechargeCount { get; private set; }

    public int GiftValue { get; private set; }

    public int SharedScore { get; private set; }

    public int KillCount { get; private set; }

    public int WeekScoreRank { get; private set; }

    public int MonthScoreRank { get; private set; }

    public int Rank { get; private set; }

    public int VipLevel { get; private set; }

    private bool rankEntranceMoviePlayed;

    private bool campEntered;

    public bool HasEnteredCamp => campEntered;

    public BattleFormationInfo FormationInfo { get; private set; }

    /// <summary>创建本局玩家，按玩家编号关联本次运行中的资产。</summary>
    public BattlePlayer(ulong uid, string name, string avatarAddress, int victoryPoint = 0, BattleFormationInfo formationInfo = null)
    {
        UId = uid;
        Name = name ?? string.Empty;
        AvatarAddress = avatarAddress ?? string.Empty;
        VictoryPoint = victoryPoint < 0 ? 0 : victoryPoint;
        FormationInfo = formationInfo;
        Growth = BattlePlayerManager.Instance.BindProfile(this);
    }

    public void AddVictoryPoint(int value)
    {
        VictoryPoint += value;
        if (VictoryPoint < 0)
        {
            VictoryPoint = 0;
        }
    }

    public void SetVictoryPoint(int value)
    {
        VictoryPoint = value < 0 ? 0 : value;
    }

    public void AddRechargeCount(int value)
    {
        RechargeCount = System.Math.Max(0, RechargeCount + value);
    }

    public void AddGiftValue(int value)
    {
        GiftValue = System.Math.Max(0, GiftValue + value);
    }

    public void AddSharedScore(int value)
    {
        SharedScore = System.Math.Max(0, SharedScore + value);
    }

    public void AddKillCount(int value = 1)
    {
        KillCount = System.Math.Max(0, KillCount + value);
    }

    public void ResetBattleStats()
    {
        RechargeCount = 0;
        GiftValue = 0;
        SharedScore = 0;
        VictoryPoint = 0;
        KillCount = 0;
        rankEntranceMoviePlayed = false;
        campEntered = false;
    }

    public bool TryMarkCampEntered()
    {
        if (campEntered)
        {
            return false;
        }

        campEntered = true;
        return true;
    }

    public void ResetRankEntranceMovie()
    {
        rankEntranceMoviePlayed = false;
    }

    public void ResetCampEntered()
    {
        campEntered = false;
    }

    public void SetProfile(string name, string avatarAddress)
    {
        Name = name ?? string.Empty;
        AvatarAddress = avatarAddress ?? string.Empty;
    }

    public void SetFormationInfo(BattleFormationInfo formationInfo)
    {
        FormationInfo = formationInfo;
    }

    public void SetScoreRanks(int weekScoreRank, int monthScoreRank)
    {
        WeekScoreRank = System.Math.Max(0, weekScoreRank);
        MonthScoreRank = System.Math.Max(0, monthScoreRank);
    }

    public void SetRank(int rank)
    {
        Rank = System.Math.Max(0, rank);
    }

    /// <summary>
    /// 设置玩家 VIP 等级。用于信息界面展示，没有配置来源时保持 0。
    /// </summary>
    public void SetVipLevel(int vipLevel)
    {
        VipLevel = System.Math.Max(0, vipLevel);
    }

    public void PlayRankEntranceMovie()
    {
        if (Rank < 1 || Rank > 100)
        {
            return;
        }

        RankShow showCfg = Rank <= 10 ? FindRankShow(Rank) : FindLastRankShow();
        if (showCfg == null || string.IsNullOrEmpty(showCfg.moviePath) || rankEntranceMoviePlayed)
        {
            return;
        }

        if (BattleMoviePanel.Instance == null)
        {
            return;
        }

        rankEntranceMoviePlayed = true;
        BattleMoviePanel.Instance.EnqueueRank(showCfg.moviePath, showCfg.movieDes, this);
    }

    /// <summary>按名次读取排行入场配置。</summary>
    private static RankShow FindRankShow(int rank)
    {
        System.Collections.Generic.List<RankShow> rankShows = RankShowConfig.Ins.ConfigDataList;
        for (int i = 0; i < rankShows.Count; i++)
        {
            if (rankShows[i].rank == rank)
            {
                return rankShows[i];
            }
        }

        return null;
    }

    /// <summary>读取排行入场表的最后一条，供 11 到 100 名播放。</summary>
    private static RankShow FindLastRankShow()
    {
        System.Collections.Generic.List<RankShow> rankShows = RankShowConfig.Ins.ConfigDataList;
        if (rankShows.Count == 0)
        {
            return null;
        }

        return rankShows[rankShows.Count - 1];
    }
}
