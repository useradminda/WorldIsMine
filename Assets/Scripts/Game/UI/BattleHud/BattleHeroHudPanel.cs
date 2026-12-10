using System.Collections.Generic;
using UnityEngine;

public class BattleHeroHudPanel : MonoBehaviour
{
    [SerializeField] private BattleHeroHudItem hudPrefab;
    [SerializeField] private Transform hudRoot;
    [SerializeField] private float positionRefreshInterval;

    private readonly Queue<BattleHeroHudItem> cache = new Queue<BattleHeroHudItem>();
    private readonly Dictionary<UnitLogicBase, BattleHeroHudItem> activeHuds = new Dictionary<UnitLogicBase, BattleHeroHudItem>();

    public BattleHeroHudItem CreateHud(UnitLogicBase heroLogic, int level, int experience, int maxExperience, int stars)
    {
        if (heroLogic == null || hudPrefab == null || activeHuds.ContainsKey(heroLogic)) return null;
        BattleHeroHudItem item = cache.Count > 0 ? cache.Dequeue() : Instantiate(hudPrefab, hudRoot);
        activeHuds.Add(heroLogic, item);
        item.Bind(heroLogic, level, experience, maxExperience, stars, positionRefreshInterval);
        return item;
    }

    public void RemoveHud(UnitLogicBase heroLogic)
    {
        if (heroLogic == null || !activeHuds.TryGetValue(heroLogic, out BattleHeroHudItem item)) return;
        activeHuds.Remove(heroLogic);
        item.Unbind();
        cache.Enqueue(item);
    }

    public void RefreshHp(UnitLogicBase heroLogic)
    {
        if (heroLogic != null && activeHuds.TryGetValue(heroLogic, out BattleHeroHudItem item)) item.RefreshHp();
    }

    public void SetExperience(UnitLogicBase heroLogic, int level, int experience, int maxExperience, int stars)
    {
        if (heroLogic != null && activeHuds.TryGetValue(heroLogic, out BattleHeroHudItem item))
        {
            item.SetExperience(level, experience, maxExperience, stars);
        }
    }

    public void RefreshPositions(float deltaTime)
    {
        foreach (BattleHeroHudItem item in activeHuds.Values) item.RefreshPosition(deltaTime);
    }

    public void ClearAll()
    {
        foreach (BattleHeroHudItem item in activeHuds.Values)
        {
            item.Unbind();
            cache.Enqueue(item);
        }
        activeHuds.Clear();
    }
}
