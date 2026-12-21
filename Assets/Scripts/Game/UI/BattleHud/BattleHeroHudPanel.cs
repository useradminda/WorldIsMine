using System.Collections.Generic;
using UnityEngine;

public class BattleHeroHudPanel : MonoBehaviour
{
    [SerializeField] private BattleHeroHudItem hudPrefab;
    [SerializeField] private Transform hudRoot;
    [SerializeField] private float positionRefreshInterval;

    private readonly Queue<BattleHeroHudItem> cache = new Queue<BattleHeroHudItem>();
    private readonly Dictionary<UnitLogicBase, BattleHeroHudItem> activeHuds = new Dictionary<UnitLogicBase, BattleHeroHudItem>();

    /// <summary>绑定头顶信息，未取得养成记录时使用传入的累计星角数。</summary>
    public BattleHeroHudItem CreateHud(UnitLogicBase heroLogic, int level, int experience, int maxExperience, int cornerStar)
    {
        if (heroLogic == null || hudPrefab == null || activeHuds.ContainsKey(heroLogic)) return null;
        BattleHeroHudItem item = cache.Count > 0 ? cache.Dequeue() : Instantiate(hudPrefab, hudRoot);
        activeHuds.Add(heroLogic, item);
        item.Bind(heroLogic, level, experience, maxExperience, cornerStar, positionRefreshInterval);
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

    /// <summary>按累计星角数同步武将头顶的升星进度。</summary>
    public void SetExperience(UnitLogicBase heroLogic, int level, int experience, int maxExperience, int cornerStar)
    {
        if (heroLogic != null && activeHuds.TryGetValue(heroLogic, out BattleHeroHudItem item))
        {
            item.SetExperience(level, experience, maxExperience, cornerStar);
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
