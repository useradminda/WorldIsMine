using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 鎴樻枟鍦烘櫙澶撮《 HUD 鐨勫崟渚嬫€诲叆鍙ｃ€?/// 澶栭儴鍙€氳繃鏈被鍒涘缓鑻遍泟 HUD銆佸垱寤哄＋鍏电粍 HUD銆佹洿鏂扮粍琛€閲忓拰鍥炴敹 HUD銆?/// </summary>
[DefaultExecutionOrder(100)]
public class BattleHUDPanel : MonoBehaviour
{
    [SerializeField] private BattleHeroHudPanel heroHudPanel;
    [SerializeField] private BattleSoldierHudPanel soldierHudPanel;

    /// <summary>褰撳墠鎴樻枟 HUD 鎬荤鐞嗗櫒瀹炰緥銆?/summary>
    public static BattleHUDPanel Instance { get; private set; }

    /// <summary>HUD 鎬荤鐞嗗櫒鍒濆鍖栧苟娉ㄥ唽鍗曚緥銆?/summary>
    private void Awake()
    {
        Instance = this;
        if (heroHudPanel == null) heroHudPanel = GetComponentInChildren<BattleHeroHudPanel>(true);
        if (soldierHudPanel == null) soldierHudPanel = GetComponentInChildren<BattleSoldierHudPanel>(true);
    }

    /// <summary>HUD 鎬荤鐞嗗櫒閿€姣佹椂娓呯悊鍗曚緥銆?/summary>
    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>鍦ㄦā鍨嬪拰鐩告満鏇存柊鍚庯紝鎸夋寚瀹氬埛鏂伴鐜囨洿鏂拌嫳闆勫拰澹叺 HUD 鐨勮窡闅忎綅缃€?/summary>
    private void LateUpdate()
    {
        float deltaTime = Time.unscaledDeltaTime;
        heroHudPanel?.RefreshPositions(deltaTime);
        soldierHudPanel?.RefreshPositions(deltaTime);
    }

    /// <summary>鍒涘缓鎴栧鐢ㄤ竴涓嫳闆勫ご椤?HUD銆?/summary>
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

    /// <summary>鍥炴敹鎸囧畾鑻遍泟鐨勫ご椤?HUD銆?/summary>
    public void RemoveHeroHud(UnitLogicBase heroLogic)
    {
        heroHudPanel?.RemoveHud(heroLogic);
    }

    /// <summary>鍒锋柊鎸囧畾鑻遍泟 HUD 鐨勫綋鍓嶈閲忋€?/summary>
    public void RefreshHeroHp(UnitLogicBase heroLogic)
    {
        heroHudPanel?.RefreshHp(heroLogic);
    }

    /// <summary>璁剧疆鎸囧畾鑻遍泟 HUD 鐨勭瓑绾с€佺粡楠屽拰鏄熺骇銆?/summary>
    public void SetHeroExperience(UnitLogicBase heroLogic, int level, int experience, int maxExperience, int stars)
    {
        heroHudPanel?.SetExperience(heroLogic, level, experience, maxExperience, stars);
    }

    /// <summary>鍒涘缓鎴栧鐢ㄤ竴缁勫＋鍏电殑鎬昏閲?HUD銆?/summary>
    public long CreateSoldierGroupHud(IList<UnitLogicBase> soldierLogics, BattlePlayer player, float refreshInterval = 0f)
    {
        return soldierHudPanel == null ? 0 : soldierHudPanel.CreateGroupHud(soldierLogics, player, refreshInterval);
    }

    /// <summary>浠庡＋鍏电粍 HUD 涓Щ闄ゆ浜℃垨鍥炴敹鐨勫＋鍏点€?/summary>
    public void RemoveSoldierFromGroup(long groupId, UnitLogicBase soldierLogic)
    {
        soldierHudPanel?.RemoveSoldier(groupId, soldierLogic);
    }

    /// <summary>鐩存帴鍥炴敹涓€缁勫＋鍏?HUD銆?/summary>
    public void RemoveSoldierGroupHud(long groupId)
    {
        soldierHudPanel?.RemoveGroup(groupId);
    }

    /// <summary>
    /// 娓呯悊鏈満鎴樻枟鎵€鏈夎嫳闆勫拰澹叺 HUD銆?    /// </summary>
    public void ClearAll()
    {
        heroHudPanel?.ClearAll();
        soldierHudPanel?.ClearAll();
    }
}
