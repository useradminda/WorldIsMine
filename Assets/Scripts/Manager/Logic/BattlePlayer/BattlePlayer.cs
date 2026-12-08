using UnityEngine;

/// <summary>
/// 对局玩家数据对象，保存玩家身份、胜点和排行榜名次。
/// 该对象独立于 UnitLogicBase、UnitView 和预制体，适合单位循环复用以及英雄重生时继续保留归属。
/// </summary>
public sealed class BattlePlayer
{
    /// <summary>玩家头像地址，可以是资源路径或外部头像地址。</summary>
    public string AvatarAddress { get; private set; }

    /// <summary>玩家唯一标识。</summary>
    public int UId { get; private set; }

    /// <summary>玩家名称。</summary>
    public string Name { get; private set; }

    /// <summary>玩家当前胜点。</summary>
    public int VictoryPoint { get; private set; }

    /// <summary>本场战斗的充值金额统计。</summary>
    public int RechargeCount { get; private set; }

    /// <summary>本场战斗玩家送礼累计额度。</summary>
    public int GiftValue { get; private set; }

    /// <summary>本场战斗分配给该玩家的积分。</summary>
    public int SharedScore { get; private set; }

    /// <summary>本场战斗的击杀数量。</summary>
    public int KillCount { get; private set; }

    /// <summary>玩家当前周积分排行名次，前三名获得周排行英雄特效。</summary>
    public int WeekScoreRank { get; private set; }

    /// <summary>玩家当前月积分排行名次，前三名获得月排行英雄特效。</summary>
    public int MonthScoreRank { get; private set; }

    /// <summary>玩家排行榜名次。1 为第一名，0 表示未上榜。100 名以内的召唤会播放入场视频。</summary>
    public int Rank { get; private set; }

    /// <summary>本场战斗是否已经播放过入场视频。</summary>
    private bool rankEntranceMoviePlayed;

    /// <summary>本场战斗是否已经加入过阵营并触发过入场提示。</summary>
    private bool campEntered;

    /// <summary>玩家本场是否已经加入阵营。</summary>
    public bool HasEnteredCamp => campEntered;

    /// <summary>玩家当前队形信息，红方默认左侧，蓝方默认右侧。</summary>
    public BattleFormationInfo FormationInfo { get; private set; }

    /// <summary>创建一个玩家数据对象。</summary>
    public BattlePlayer(int uid, string name, string avatarAddress, int victoryPoint = 0, BattleFormationInfo formationInfo = null)
    {
        UId = uid;
        Name = name ?? string.Empty;
        AvatarAddress = avatarAddress ?? string.Empty;
        VictoryPoint = victoryPoint < 0 ? 0 : victoryPoint;
        FormationInfo = formationInfo;
    }

    /// <summary>修改玩家胜点，胜点不会低于零。</summary>
    public void AddVictoryPoint(int value)
    {
        VictoryPoint += value;
        if (VictoryPoint < 0)
        {
            VictoryPoint = 0;
        }
    }

    /// <summary>直接设置玩家胜点。</summary>
    public void SetVictoryPoint(int value)
    {
        VictoryPoint = value < 0 ? 0 : value;
    }

    /// <summary>增加本场战斗充值统计。</summary>
    public void AddRechargeCount(int value)
    {
        RechargeCount = System.Math.Max(0, RechargeCount + value);
    }

    /// <summary>增加本场战斗送礼额度。</summary>
    public void AddGiftValue(int value)
    {
        GiftValue = System.Math.Max(0, GiftValue + value);
    }

    /// <summary>增加本场战斗分配积分。</summary>
    public void AddSharedScore(int value)
    {
        SharedScore = System.Math.Max(0, SharedScore + value);
    }

    /// <summary>增加本场战斗击杀数量。</summary>
    public void AddKillCount(int value = 1)
    {
        KillCount = System.Math.Max(0, KillCount + value);
    }

    /// <summary>清零本场战斗统计数据。</summary>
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

    /// <summary>记录玩家本场第一次加入阵营。已经加入过时返回 false。</summary>
    public bool TryMarkCampEntered()
    {
        if (campEntered)
        {
            return false;
        }

        campEntered = true;
        return true;
    }

    /// <summary>允许该玩家在新的一场战斗中再次播放入场视频。</summary>
    public void ResetRankEntranceMovie()
    {
        rankEntranceMoviePlayed = false;
    }

    /// <summary>允许该玩家在新的一场战斗中再次加入阵营并触发入场提示。</summary>
    public void ResetCampEntered()
    {
        campEntered = false;
    }

    /// <summary>更新玩家基础资料。</summary>
    public void SetProfile(string name, string avatarAddress)
    {
        Name = name ?? string.Empty;
        AvatarAddress = avatarAddress ?? string.Empty;
    }

    /// <summary>设置玩家当前队形信息。</summary>
    public void SetFormationInfo(BattleFormationInfo formationInfo)
    {
        FormationInfo = formationInfo;
    }

    /// <summary>设置玩家周积分和月积分排行名次。</summary>
    public void SetScoreRanks(int weekScoreRank, int monthScoreRank)
    {
        WeekScoreRank = System.Math.Max(0, weekScoreRank);
        MonthScoreRank = System.Math.Max(0, monthScoreRank);
    }

    /// <summary>设置玩家排行榜名次，名次不会低于零。</summary>
    public void SetRank(int rank)
    {
        Rank = System.Math.Max(0, rank);
    }

    /// <summary>
    /// 按排行榜名次把入场视频加入播放队列。
    /// 1 到 10 名使用相同 rank 的视频，11 到 100 名使用 rank 为 11 的视频，事件名称使用配置中的 des。
    /// </summary>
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
