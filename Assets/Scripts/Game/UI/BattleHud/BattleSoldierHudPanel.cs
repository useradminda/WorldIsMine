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

    /// <summary>把士兵放进指定血条组。组还不存在时用这个编号新建，已存在则追加进去。</summary>
    public void AddSoldierToGroup(long groupId, UnitLogicBase soldierLogic, BattlePlayer player)
    {
        if (groupId <= 0 || soldierLogic == null || player == null || hudPrefab == null)
        {
            return;
        }

        if (!activeHuds.TryGetValue(groupId, out BattleSoldierHudItem item))
        {
            item = cache.Count > 0 ? cache.Dequeue() : Instantiate(hudPrefab, hudRoot);
            activeHuds.Add(groupId, item);
            groupPlayers.Add(groupId, player);
            item.Bind(new List<UnitLogicBase> { soldierLogic }, player, positionRefreshInterval);
        }
        else
        {
            item.AddSoldier(soldierLogic);
        }

        soldierLogic.SetSoldierHudGroupId(groupId);
    }

    public long CreateGroupHud(IList<UnitLogicBase> soldierLogics, BattlePlayer player, float refreshInterval)
    {
        if (soldierLogics == null || soldierLogics.Count == 0 || player == null || hudPrefab == null) return 0;
        long groupId = BattleDefine.AllocateSoldierHudGroupId();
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
    }
}
