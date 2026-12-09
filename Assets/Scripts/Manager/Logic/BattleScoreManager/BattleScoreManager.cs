using System;
using System.Collections.Generic;
using ZTools;
/// <summary>直播弹幕对局的全局胜点与积分。积分用于排行，胜点用于释放全局技能。</summary>
public class BattleScoreManager : Singleton<BattleScoreManager>
{
    public int Score { get; private set; }
    /// <summary>当前积分池总数。</summary>
    public int TotalScore => Score;
    public int VictoryPoint { get; private set; }
    public event Action<int, int> Changed;

    /// <summary>按城池最大血量初始化本场积分池。</summary>
    public void InitializeScorePool(int cityMaxHp)
    {
        Score = Math.Max(0, cityMaxHp);
        VictoryPoint = 0;
        NotifyChanged();
    }

    /// <summary>构造全局战绩管理器。</summary>
    public BattleScoreManager()
    {
    }

    /// <summary>增加积分。</summary>
    public void AddScore(int value)
    {
        ChangeScore(value);
    }

    /// <summary>扣除积分，积分不会低于零。</summary>
    public void RemoveScore(int value)
    {
        ChangeScore(-Math.Abs(value));
    }

    /// <summary>增加胜点。</summary>
    public void AddVictoryPoint(int value)
    {
        ChangeVictoryPoint(value);
    }

    /// <summary>扣除胜点，胜点不会低于零。</summary>
    public void RemoveVictoryPoint(int value)
    {
        ChangeVictoryPoint(-Math.Abs(value));
    }

    /// <summary>根据有效伤害增加积分。</summary>
    public void AddDamageReward(int damage, int scorePerDamage = 1)
    {
        if (damage > 0)
        {
            AddScore(damage * scorePerDamage);
        }
    }

    /// <summary>根据受击目标类型增加伤害积分，士兵英雄每点伤害十积分，城池每点伤害一积分。</summary>
    public void AddDamageScore(int damage, EUnitType targetType)
    {
        if (damage <= 0)
        {
            return;
        }

        int scorePerDamage = targetType == EUnitType.Wall ? 1 : 10;
        long score = (long)damage * scorePerDamage;
        AddScore(score > int.MaxValue ? int.MaxValue : (int)score);
    }

    /// <summary>处理击杀奖励。</summary>
    public void AddKillReward(int victoryPoint, int score)
    {
        AddVictoryPoint(victoryPoint);
        AddScore(score);
    }

    /// <summary>处理关键目标奖励。</summary>
    public void AddObjectiveReward(int victoryPoint, int score)
    {
        AddVictoryPoint(victoryPoint);
        AddScore(score);
    }

    /// <summary>尝试消耗胜点释放全局技能。</summary>
    public bool TryCastGlobalSkill(int cost, Func<bool> skill)
    {
        if (cost < 0 || VictoryPoint < cost || skill == null)
        {
            return false;
        }

        if (!skill.Invoke())
        {
            return false;
        }

        VictoryPoint -= cost;
        Changed?.Invoke(Score, VictoryPoint);
        return true;
    }

    /// <summary>胜方按充值排行瓜分当前积分池，第一名 50%，第二名 30%，第三名 20%。败方保留战斗过程中的积分。</summary>
    public void DistributeScorePool(ECampType winnerCamp)
    {
        List<BattlePlayer> winners = CollectWinnerPlayers(winnerCamp);
        winners.Sort(CompareWinnerRecharge);
        int[] shareRates = { 50, 30, 20 };
        int shareCount = Math.Min(shareRates.Length, winners.Count);
        for (int i = 0; i < shareCount; i++)
        {
            int share = (int)((long)Score * shareRates[i] / 100L);
            winners[i].AddSharedScore(share);
        }
    }

    /// <summary>胜方充值玩家发放本场胜点：第一名 5，第二名 3，第三名 2，其余充值玩家 1。败方不加也不扣。</summary>
    public void DistributeVictoryPoints(ECampType winnerCamp)
    {
        List<BattlePlayer> payers = CollectWinnerPayers(winnerCamp);
        payers.Sort(CompareWinnerRecharge);
        int[] rankPoints = { 5, 3, 2 };
        for (int i = 0; i < payers.Count; i++)
        {
            int point = i < rankPoints.Length ? rankPoints[i] : 1;
            payers[i].AddVictoryPoint(point);
        }
    }

    /// <summary>收集胜利阵营里本场有充值的玩家。</summary>
    private static List<BattlePlayer> CollectWinnerPayers(ECampType winnerCamp)
    {
        List<BattlePlayer> payers = new List<BattlePlayer>();
        List<BattlePlayer> winners = CollectWinnerPlayers(winnerCamp);
        for (int i = 0; i < winners.Count; i++)
        {
            if (winners[i].RechargeCount > 0)
            {
                payers.Add(winners[i]);
            }
        }

        return payers;
    }

    /// <summary>收集已加入胜利阵营的玩家。</summary>
    private static List<BattlePlayer> CollectWinnerPlayers(ECampType winnerCamp)
    {
        List<BattlePlayer> winners = new List<BattlePlayer>();
        List<BattlePlayer> players = BattlePlayerManager.Instance.GetAllPlayers();
        for (int i = 0; i < players.Count; i++)
        {
            BattlePlayer player = players[i];
            if (player.FormationInfo != null && player.FormationInfo.CampType == winnerCamp)
            {
                winners.Add(player);
            }
        }

        return winners;
    }

    /// <summary>胜方瓜分名次按充值从高到低，充值相同再比战斗积分和击杀。</summary>
    private static int CompareWinnerRecharge(BattlePlayer left, BattlePlayer right)
    {
        int result = right.RechargeCount.CompareTo(left.RechargeCount);
        if (result != 0)
        {
            return result;
        }

        result = right.SharedScore.CompareTo(left.SharedScore);
        return result != 0 ? result : right.KillCount.CompareTo(left.KillCount);
    }

    /// <summary>重置本场对局的积分和胜点。</summary>
    public void Reset()
    {
        Score = 0;
        VictoryPoint = 0;
        NotifyChanged();
    }

    private void ChangeScore(int value)
    {
        Score = Math.Max(0, Score + value);
        NotifyChanged();
    }

    private void ChangeVictoryPoint(int value)
    {
        VictoryPoint = Math.Max(0, VictoryPoint + value);
        NotifyChanged();
    }

    private void NotifyChanged()
    {
        if (Changed != null)
        {
            Changed(Score, VictoryPoint);
        }
    }
}
