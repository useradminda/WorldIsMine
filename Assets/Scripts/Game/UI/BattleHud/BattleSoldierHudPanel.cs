using System.Collections.Generic;
using UnityEngine;

public class BattleSoldierHudPanel : MonoBehaviour
{
    [SerializeField] private BattleSoldierHudItem hudPrefab;
    [SerializeField] private Transform hudRoot;
    [SerializeField] private float positionRefreshInterval;

    private readonly Queue<BattleSoldierHudItem> cache = new Queue<BattleSoldierHudItem>();
    private readonly Dictionary<long, BattleSoldierHudItem> activeHuds = new Dictionary<long, BattleSoldierHudItem>();
    private readonly Dictionary<long, BattlePlayer> groupPlayers = new Dictionary<long, BattlePlayer>();
    private long nextGroupId = 1;

    public long CreateGroupHud(IList<UnitLogicBase> soldierLogics, BattlePlayer player, float refreshInterval)
    {
        if (soldierLogics == null || soldierLogics.Count == 0 || player == null || hudPrefab == null) return 0;
        long groupId = nextGroupId++;
        BattleSoldierHudItem item = cache.Count > 0 ? cache.Dequeue() : Instantiate(hudPrefab, hudRoot);
        activeHuds.Add(groupId, item);
        groupPlayers.Add(groupId, player);
        item.Bind(soldierLogics, player, refreshInterval > 0f ? refreshInterval : positionRefreshInterval);
        for (int i = 0; i < soldierLogics.Count; i++)
        {
            soldierLogics[i]?.SetSoldierHudGroupId(groupId);
        }
        return groupId;
    }

    public void RemoveSoldier(long groupId, UnitLogicBase soldierLogic)
    {
        if (!activeHuds.TryGetValue(groupId, out BattleSoldierHudItem item)) return;
        item.RemoveSoldier(soldierLogic);
        if (!item.gameObject.activeSelf) RemoveGroup(groupId);
    }

    public void RemoveGroup(long groupId)
    {
        if (!activeHuds.TryGetValue(groupId, out BattleSoldierHudItem item)) return;
        activeHuds.Remove(groupId);
        groupPlayers.Remove(groupId);
        item.Unbind();
        cache.Enqueue(item);
    }

    public void RefreshPositions(float deltaTime)
    {
        foreach (BattleSoldierHudItem item in activeHuds.Values) item.RefreshPosition(deltaTime);
    }

    public void ClearAll()
    {
        foreach (BattleSoldierHudItem item in activeHuds.Values)
        {
            item.Unbind();
            cache.Enqueue(item);
        }
        activeHuds.Clear();
        groupPlayers.Clear();
        nextGroupId = 1;
    }
}
