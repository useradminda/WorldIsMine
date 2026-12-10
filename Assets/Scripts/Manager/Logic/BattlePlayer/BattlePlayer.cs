using UnityEngine;

public sealed class BattlePlayer
{

    public string AvatarAddress { get; private set; }

    public int UId { get; private set; }

    public string Name { get; private set; }

    public int VictoryPoint { get; private set; }

    public int RechargeCount { get; private set; }

    public int GiftValue { get; private set; }

    public int SharedScore { get; private set; }

    public int KillCount { get; private set; }

    public int WeekScoreRank { get; private set; }

    public int MonthScoreRank { get; private set; }

    public int Rank { get; private set; }

    private bool rankEntranceMoviePlayed;

    private bool campEntered;

    public bool HasEnteredCamp => campEntered;

    public BattleFormationInfo FormationInfo { get; private set; }

    public BattlePlayer(int uid, string name, string avatarAddress, int victoryPoint = 0, BattleFormationInfo formationInfo = null)
    {
        UId = uid;
        Name = name ?? string.Empty;
        AvatarAddress = avatarAddress ?? string.Empty;
        VictoryPoint = victoryPoint < 0 ? 0 : victoryPoint;
        FormationInfo = formationInfo;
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

    public void PlayRankEntranceMovie()
    {
        if (Rank < 1 || Rank > 100)
        {
            return;
        }

        int showRank = Rank <= 10 ? Rank : 11;
        RankShow showCfg = RankShowConfig.Ins.SearchByRank(showRank);
        if (showCfg == null || string.IsNullOrEmpty(showCfg.moviePath) || rankEntranceMoviePlayed)
        {
            return;
        }

        if (BattleMoviePanel.Instance == null)
        {
            return;
        }

        rankEntranceMoviePlayed = true;
        BattleMoviePanel.Instance.EnqueueRank(showCfg.moviePath, showCfg.des, this);
    }
}
