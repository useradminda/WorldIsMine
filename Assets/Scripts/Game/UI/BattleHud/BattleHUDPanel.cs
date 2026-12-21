using System.Collections.Generic;
using UnityEngine;

[DefaultExecutionOrder(100)]
public class BattleHUDPanel : MonoBehaviour
{
    [SerializeField] private BattleHeroHudPanel heroHudPanel;
    [SerializeField] private BattleSoldierHudPanel soldierHudPanel;

    public static BattleHUDPanel Instance { get; private set; }

    private void Awake()
    {
        Instance = this;
        if (heroHudPanel == null) heroHudPanel = GetComponentInChildren<BattleHeroHudPanel>(true);
        if (soldierHudPanel == null) soldierHudPanel = GetComponentInChildren<BattleSoldierHudPanel>(true);
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void LateUpdate()
    {
        float deltaTime = Time.unscaledDeltaTime;
        heroHudPanel?.RefreshPositions(deltaTime);
        soldierHudPanel?.RefreshPositions(deltaTime);
    }

    /// <summary>创建武将头顶信息，等级和星阶由对应条目订阅玩家的养成记录。</summary>
    public BattleHeroHudItem CreateHeroHud(UnitLogicBase heroLogic, int level = 1, int experience = 0, int maxExperience = 1, int cornerStar = 0)
    {
        return heroHudPanel == null ? null : heroHudPanel.CreateHud(heroLogic, level, experience, maxExperience, cornerStar);
    }

    public void RemoveHeroHud(UnitLogicBase heroLogic)
    {
        heroHudPanel?.RemoveHud(heroLogic);
    }

    public void RefreshHeroHp(UnitLogicBase heroLogic)
    {
        heroHudPanel?.RefreshHp(heroLogic);
    }

    /// <summary>更新武将头顶的等级、经验和累计星角数。</summary>
    public void SetHeroExperience(UnitLogicBase heroLogic, int level, int experience, int maxExperience, int cornerStar)
    {
        heroHudPanel?.SetExperience(heroLogic, level, experience, maxExperience, cornerStar);
    }

    /// <summary>按已有组编号挂士兵。同组血条已在就追加，没有就用这个编号创建。</summary>
    public void AddSoldierToGroup(long groupId, UnitLogicBase soldierLogic, BattlePlayer player)
    {
        soldierHudPanel?.AddSoldierToGroup(groupId, soldierLogic, player);
    }

    public long CreateSoldierGroupHud(IList<UnitLogicBase> soldierLogics, BattlePlayer player, float refreshInterval = 0f)
    {
        return soldierHudPanel == null ? 0 : soldierHudPanel.CreateGroupHud(soldierLogics, player, refreshInterval);
    }

    public void RemoveSoldierFromGroup(long groupId, UnitLogicBase soldierLogic)
    {
        soldierHudPanel?.RemoveSoldier(groupId, soldierLogic);
    }

    public void RemoveSoldierGroupHud(long groupId)
    {
        soldierHudPanel?.RemoveGroup(groupId);
    }

    public void ClearAll()
    {
        heroHudPanel?.ClearAll();
        soldierHudPanel?.ClearAll();
    }
}
