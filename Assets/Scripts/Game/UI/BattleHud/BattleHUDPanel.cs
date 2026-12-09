using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 战斗 HUD 的统一管理面板，负责英雄 HUD 和士兵组 HUD 的创建、刷新与移除。
/// </summary>
[DefaultExecutionOrder(100)]
public class BattleHUDPanel : MonoBehaviour
{
    [SerializeField] private BattleHeroHudPanel heroHudPanel;
    [SerializeField] private BattleSoldierHudPanel soldierHudPanel;

    /// <summary>当前场景中的战斗 HUD 管理器实例。</summary>
    public static BattleHUDPanel Instance { get; private set; }

    /// <summary>初始化单例，并获取未在 Inspector 中绑定的子面板。</summary>
    private void Awake()
    {
        Instance = this;
        if (heroHudPanel == null) heroHudPanel = GetComponentInChildren<BattleHeroHudPanel>(true);
        if (soldierHudPanel == null) soldierHudPanel = GetComponentInChildren<BattleSoldierHudPanel>(true);
    }

    /// <summary>销毁面板时清理单例引用。</summary>
    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>每帧使用未缩放时间刷新英雄和士兵 HUD 的跟随位置。</summary>
    private void LateUpdate()
    {
        float deltaTime = Time.unscaledDeltaTime;
        heroHudPanel?.RefreshPositions(deltaTime);
        soldierHudPanel?.RefreshPositions(deltaTime);
    }

    /// <summary>创建英雄 HUD，并在传入英雄逻辑对象时同步英雄等级、经验和星级。</summary>
    public BattleHeroHudItem CreateHeroHud(UnitLogicBase heroLogic, int level = 1, int experience = 0, int maxExperience = 1, int stars = 0)
    {
        if (heroLogic != null && heroLogic.SoliderCfg != null && UnitFactory.IsHero(heroLogic.SoliderCfg.id))
        {
            level = heroLogic.HeroLevel;
            experience = heroLogic.HeroExperience;
            maxExperience = heroLogic.HeroMaxExperience;
            stars = 1;
        }
        return heroHudPanel == null ? null : heroHudPanel.CreateHud(heroLogic, level, experience, maxExperience, stars);
    }

    /// <summary>移除指定英雄的 HUD。</summary>
    public void RemoveHeroHud(UnitLogicBase heroLogic)
    {
        heroHudPanel?.RemoveHud(heroLogic);
    }

    /// <summary>刷新指定英雄 HUD 的生命值显示。</summary>
    public void RefreshHeroHp(UnitLogicBase heroLogic)
    {
        heroHudPanel?.RefreshHp(heroLogic);
    }

    /// <summary>设置指定英雄 HUD 的等级、经验和星级显示。</summary>
    public void SetHeroExperience(UnitLogicBase heroLogic, int level, int experience, int maxExperience, int stars)
    {
        heroHudPanel?.SetExperience(heroLogic, level, experience, maxExperience, stars);
    }

    /// <summary>创建士兵组 HUD，并返回该 HUD 组的唯一标识。</summary>
    public long CreateSoldierGroupHud(IList<UnitLogicBase> soldierLogics, BattlePlayer player, float refreshInterval = 0f)
    {
        return soldierHudPanel == null ? 0 : soldierHudPanel.CreateGroupHud(soldierLogics, player, refreshInterval);
    }

    /// <summary>从指定士兵组 HUD 中移除一个士兵。</summary>
    public void RemoveSoldierFromGroup(long groupId, UnitLogicBase soldierLogic)
    {
        soldierHudPanel?.RemoveSoldier(groupId, soldierLogic);
    }

    /// <summary>移除指定的士兵组 HUD。</summary>
    public void RemoveSoldierGroupHud(long groupId)
    {
        soldierHudPanel?.RemoveGroup(groupId);
    }

    /// <summary>清理所有英雄 HUD 和士兵组 HUD。</summary>
    public void ClearAll()
    {
        heroHudPanel?.ClearAll();
        soldierHudPanel?.ClearAll();
    }
}
