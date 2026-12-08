using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 本场入场玩家的送礼排行面板。
/// 由 BattlePanel 持有。红蓝各挂一个条目预制体，按充值从高到低、名次从优到劣各生成最多 3 条。
/// </summary>
public class BattlePlayerGiftSortPanel : MonoBehaviour
{
    private const int MaxDisplayCount = 3;

    [SerializeField] private BattlePlayerGiftSortItem redItemPrefab;
    [SerializeField] private Transform redItemRoot;
    [SerializeField] private BattlePlayerGiftSortItem blueItemPrefab;
    [SerializeField] private Transform blueItemRoot;

    private readonly List<BattlePlayerGiftSortItem> redItems = new List<BattlePlayerGiftSortItem>();
    private readonly List<BattlePlayerGiftSortItem> blueItems = new List<BattlePlayerGiftSortItem>();

    /// <summary>按当前充值和榜单名次重绘红蓝两侧排行。</summary>
    public void Refresh()
    {
        RefreshCamp(ECampType.Red, redItemPrefab, redItemRoot, redItems);
        RefreshCamp(ECampType.Blue, blueItemPrefab, blueItemRoot, blueItems);
    }

    /// <summary>隐藏两侧已生成的排行条目。</summary>
    public void ClearBattle()
    {
        ClearItems(redItems);
        ClearItems(blueItems);
    }

    /// <summary>按需要生成并刷新一个阵营的前三名。</summary>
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

    /// <summary>条目数量不足时，用对应阵营的预制体补足。</summary>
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

    /// <summary>收集本场已加入指定阵营的玩家。</summary>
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

    /// <summary>充值高的在前；充值相同时，榜单名次小的在前，未上榜排在最后。</summary>
    private int ComparePlayer(BattlePlayer left, BattlePlayer right)
    {
        int rechargeCompare = right.RechargeCount.CompareTo(left.RechargeCount);
        if (rechargeCompare != 0)
        {
            return rechargeCompare;
        }

        return GetRankOrder(left.Rank).CompareTo(GetRankOrder(right.Rank));
    }

    /// <summary>把未上榜名次放到已上榜名次之后。</summary>
    private int GetRankOrder(int rank)
    {
        return rank <= 0 ? int.MaxValue : rank;
    }

    /// <summary>隐藏一组已生成的排行条目。</summary>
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
