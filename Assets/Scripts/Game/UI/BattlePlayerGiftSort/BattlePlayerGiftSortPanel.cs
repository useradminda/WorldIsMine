using System.Collections.Generic;
using UnityEngine;

public class BattlePlayerGiftSortPanel : MonoBehaviour
{
    private const int MaxDisplayCount = 3;

    [SerializeField] private BattlePlayerGiftSortItem redItemPrefab;
    [SerializeField] private Transform redItemRoot;
    [SerializeField] private BattlePlayerGiftSortItem blueItemPrefab;
    [SerializeField] private Transform blueItemRoot;

    private readonly List<BattlePlayerGiftSortItem> redItems = new List<BattlePlayerGiftSortItem>();
    private readonly List<BattlePlayerGiftSortItem> blueItems = new List<BattlePlayerGiftSortItem>();

    public void Refresh()
    {
        RefreshCamp(ECampType.Red, redItemPrefab, redItemRoot, redItems);
        RefreshCamp(ECampType.Blue, blueItemPrefab, blueItemRoot, blueItems);
    }

    public void ClearBattle()
    {
        ClearItems(redItems);
        ClearItems(blueItems);
    }

    private void RefreshCamp(ECampType campType, BattlePlayerGiftSortItem itemPrefab, Transform itemRoot, List<BattlePlayerGiftSortItem> items)
    {
        List<BattlePlayer> players = CollectCampPlayers(campType);
        players.Sort(ComparePlayer);
        int displayCount = Mathf.Min(MaxDisplayCount, players.Count);
        EnsureItemCount(itemPrefab, itemRoot, items, displayCount);

        for (int i = 0; i < items.Count; i++)
        {
            if (i < displayCount)
            {
                items[i].SetData(players[i]);
            }
            else
            {
                items[i].ClearData();
            }
        }
    }

    private void EnsureItemCount(BattlePlayerGiftSortItem itemPrefab, Transform itemRoot, List<BattlePlayerGiftSortItem> items, int count)
    {
        if (itemPrefab == null || itemRoot == null)
        {
            return;
        }

        while (items.Count < count)
        {
            BattlePlayerGiftSortItem item = Instantiate(itemPrefab, itemRoot);
            item.ClearData();
            items.Add(item);
        }
    }

    private List<BattlePlayer> CollectCampPlayers(ECampType campType)
    {
        List<BattlePlayer> result = new List<BattlePlayer>();
        List<BattlePlayer> players = BattlePlayerManager.Instance.GetAllPlayers();
        for (int i = 0; i < players.Count; i++)
        {
            BattlePlayer player = players[i];
            if (player.HasEnteredCamp && player.FormationInfo != null && player.FormationInfo.CampType == campType)
            {
                result.Add(player);
            }
        }

        return result;
    }

    private int ComparePlayer(BattlePlayer left, BattlePlayer right)
    {
        int rechargeCompare = right.RechargeCount.CompareTo(left.RechargeCount);
        if (rechargeCompare != 0)
        {
            return rechargeCompare;
        }

        return GetRankOrder(left.Rank).CompareTo(GetRankOrder(right.Rank));
    }

    private int GetRankOrder(int rank)
    {
        return rank <= 0 ? int.MaxValue : rank;
    }

    private void ClearItems(List<BattlePlayerGiftSortItem> items)
    {
        for (int i = 0; i < items.Count; i++)
        {
            if (items[i] != null)
            {
                items[i].ClearData();
            }
        }
    }
}
