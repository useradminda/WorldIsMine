using System;
using System.Collections.Generic;
using ZTools;

public class BattleScoreManager : Singleton<BattleScoreManager>
{
    public int Score { get; private set; }

    public int TotalScore => Score;
    public int VictoryPoint { get; private set; }
    public event Action<int, int> Changed;

    public void InitializeScorePool(int cityMaxHp)
    {
        Score = Math.Max(0, cityMaxHp);
        VictoryPoint = 0;
        NotifyChanged();
    }

    public BattleScoreManager()
    {
    }

    public void AddScore(int value)
    {
        ChangeScore(value);
    }

    public void RemoveScore(int value)
    {
        ChangeScore(-Math.Abs(value));
    }

    public void AddVictoryPoint(int value)
    {
        ChangeVictoryPoint(value);
    }

    public void RemoveVictoryPoint(int value)
    {
        ChangeVictoryPoint(-Math.Abs(value));
    }

    public void AddDamageReward(int damage, int scorePerDamage = 1)
    {
        if (damage > 0)
        {
            AddScore(damage * scorePerDamage);
        }
    }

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

    public void AddKillReward(int victoryPoint, int score)
    {
        AddVictoryPoint(victoryPoint);
        AddScore(score);
    }

    public void AddObjectiveReward(int victoryPoint, int score)
    {
        AddVictoryPoint(victoryPoint);
        AddScore(score);
    }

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
