using System;
using System.Collections.Generic;
using UnityEngine;

public class UIOperateManager : MonoBehaviour
{
    private const int MinSpawnCount = 1;
    private const int MaxSpawnCount = 3000;
    private const int GlobalStoneFlyObjectCfgId = 1001;
    private const int GlobalStoneSkillCfgId = 1001;
    private const int GlobalArrowBlueFlyObjectCfgId = 1002;
    private const int GlobalArrowBlueSkillCfgId = 1002;
    private const int GlobalArrowRedFlyObjectCfgId = 1003;
    private const int GlobalArrowRedSkillCfgId = 1003;
    private const int GlobalWoodRedFlyObjectCfgId = 1005;
    private const int GlobalWoodRedSkillCfgId = 1005;
    private const int GlobalWoodBlueFlyObjectCfgId = 1006;
    private const int GlobalWoodBlueSkillCfgId = 1006;
    private const int GlobalSoldierBuffId = 4;
    private const float ReferenceScreenWidth = 1280f;
    private const float ReferenceScreenHeight = 720f;
    private const float MinGuiScale = 1.25f;
    private const float MaxGuiScale = 3f;

    private readonly List<SoldierMenuData> redSoldiers = new List<SoldierMenuData>();
    private readonly List<SoldierMenuData> blueSoldiers = new List<SoldierMenuData>();
    private readonly List<SoldierMenuData> redHeroes = new List<SoldierMenuData>();
    private readonly List<SoldierMenuData> blueHeroes = new List<SoldierMenuData>();

    private Rect windowRect = new Rect(20f, 70f, 620f, 650f);
    private Vector2 redContentScrollPosition;
    private Vector2 blueContentScrollPosition;
    private string redSpawnCountText = "100";
    private string blueSpawnCountText = "100";
    private string redHeroSpawnCountText = "1";
    private string blueHeroSpawnCountText = "1";
    private string operationTip = string.Empty;
    private bool isMenuOpen;
    private bool configLoaded;
    private int activeTab;

    private GUIStyle campTitleStyle;
    private GUIStyle itemLabelStyle;
    private GUIStyle tipStyle;

    /// <summary>正式直播场景即使已挂载调试组件，也禁用创建士兵菜单及其快捷键。</summary>
    private void Awake()
    {
        if (WorldIsMine.Net.Platform.LivePlatform.Required)
        {
            enabled = false;
            return;
        }
        LoadSoldierConfigs();
    }

    private void Update()
    {
        bool leftCtrl = Input.GetKey(KeyCode.LeftControl);
        bool leftShift = Input.GetKey(KeyCode.LeftShift);
        bool rightCtrl = Input.GetKey(KeyCode.RightControl);
        bool rightShift = Input.GetKey(KeyCode.RightShift);

        if (leftCtrl && !leftShift && !rightCtrl && !rightShift
            && TryGetShortcutIndex(out int soldierIndex))
        {
            SpawnShortcutUnit(redSoldiers, ECampType.Red, false, soldierIndex);
            return;
        }

        if (leftShift && !leftCtrl && !rightCtrl && !rightShift
            && TryGetShortcutIndex(out int heroIndex))
        {
            SpawnShortcutUnit(redHeroes, ECampType.Red, true, heroIndex);
            return;
        }

        if (rightCtrl && !rightShift && !leftCtrl && !leftShift
            && TryGetShortcutIndex(out int weiSoldierIndex))
        {
            SpawnShortcutUnit(blueSoldiers, ECampType.Blue, false, weiSoldierIndex);
            return;
        }

        if (rightShift && !rightCtrl && !leftCtrl && !leftShift
            && TryGetShortcutIndex(out int weiHeroIndex))
        {
            SpawnShortcutUnit(blueHeroes, ECampType.Blue, true, weiHeroIndex);
        }
    }

    private bool TryGetShortcutIndex(out int index)
    {
        KeyCode[] keys =
        {
            KeyCode.Alpha1, KeyCode.Alpha2, KeyCode.Alpha3, KeyCode.Alpha4, KeyCode.Alpha5,
            KeyCode.Alpha6, KeyCode.Alpha7, KeyCode.Alpha8, KeyCode.Alpha9, KeyCode.Alpha0
        };

        for (int i = 0; i < keys.Length; i++)
        {
            if (Input.GetKeyDown(keys[i]))
            {
                index = i;
                return true;
            }
        }

        index = -1;
        return false;
    }

    private void SpawnShortcutUnit(List<SoldierMenuData> menuDataList, ECampType campType, bool isHero, int index)
    {
        if (index < 0 || index >= menuDataList.Count || !configLoaded)
        {
            return;
        }

        SoldierMenuData menuData = menuDataList[index];
        SoliderCfg config = SoliderCfgConfig.Ins.SearchById(menuData.ConfigId);
        if (config == null)
        {
            return;
        }

        SpawnSoldier(config.id, config.name, campType, isHero);
    }

    private void OnGUI()
    {
        EnsureStyles();

        float guiScale = GetGuiScale();
        Matrix4x4 oldMatrix = GUI.matrix;
        GUI.matrix = Matrix4x4.Scale(new Vector3(guiScale, guiScale, 1f));
        float guiScreenWidth = Screen.width / guiScale;
        float guiScreenHeight = Screen.height / guiScale;

        string toggleText = isMenuOpen ? "关闭创建士兵" : "打开创建士兵";
        if (GUI.Button(new Rect(20f, 20f, 140f, 40f), toggleText))
        {
            isMenuOpen = !isMenuOpen;
        }

        if (!isMenuOpen)
        {
            GUI.matrix = oldMatrix;
            return;
        }

        windowRect.width = Mathf.Clamp(guiScreenWidth * 0.48f, 480f, 720f);
        windowRect.height = Mathf.Clamp(guiScreenHeight * 0.82f, 500f, 720f);
        windowRect.x = Mathf.Clamp(windowRect.x, 0f, Mathf.Max(0f, guiScreenWidth - windowRect.width));
        windowRect.y = Mathf.Clamp(windowRect.y, 0f, Mathf.Max(0f, guiScreenHeight - windowRect.height));
        windowRect = GUI.Window(GetInstanceID() + 1, windowRect, DrawTabbedWindow, "创建士兵");
        GUI.matrix = oldMatrix;
    }

    private float GetGuiScale()
    {
        float widthScale = Screen.width / ReferenceScreenWidth;
        float heightScale = Screen.height / ReferenceScreenHeight;
        return Mathf.Clamp(Mathf.Min(widthScale, heightScale), MinGuiScale, MaxGuiScale);
    }

    private void DrawTabbedWindow(int windowId)
    {
        GUILayout.BeginHorizontal();
        if (GUILayout.Toggle(activeTab == 0, "红方", GUI.skin.button, GUILayout.Height(32f)))
        {
            activeTab = 0;
        }
        if (GUILayout.Toggle(activeTab == 1, "蓝方", GUI.skin.button, GUILayout.Height(32f)))
        {
            activeTab = 1;
        }
        if (GUILayout.Toggle(activeTab == 2, "全局技能", GUI.skin.button, GUILayout.Height(32f)))
        {
            activeTab = 2;
        }
        GUILayout.EndHorizontal();

        if (activeTab == 0)
        {
            DrawCampWindowContent(ECampType.Red, redSoldiers, redHeroes,
                ref redSpawnCountText, ref redHeroSpawnCountText, ref redContentScrollPosition);
        }
        else if (activeTab == 1)
        {
            DrawCampWindowContent(ECampType.Blue, blueSoldiers, blueHeroes,
                ref blueSpawnCountText, ref blueHeroSpawnCountText, ref blueContentScrollPosition);
        }
        else
        {
            DrawGlobalSkillButtons();
            if (!string.IsNullOrEmpty(operationTip))
            {
                GUILayout.Label(operationTip, tipStyle);
            }
        }

        GUI.DragWindow(new Rect(0f, 0f, windowRect.width - 45f, 24f));
    }

    private void DrawCampWindowContent(
        ECampType campType,
        List<SoldierMenuData> soldiers,
        List<SoldierMenuData> heroes,
        ref string soldierCountText,
        ref string heroCountText,
        ref Vector2 scrollPosition)
    {
        GUILayout.BeginVertical();
        scrollPosition = GUILayout.BeginScrollView(
            scrollPosition,
            false,
            true,
            GUILayout.Height(Mathf.Max(200f, windowRect.height - 90f)));
        if (!configLoaded)
        {
            GUILayout.Label("SoliderCfg.json 读取失败，请查看控制台日志。", tipStyle);
        }
        else
        {
            DrawSpawnCountInput("士兵出生数量", ref soldierCountText);
            GUILayout.Label("士兵", itemLabelStyle, GUILayout.Height(22f));
            DrawUnitMenuGrid(soldiers, campType, false);
            DrawSpawnCountInput("英雄出生数量", ref heroCountText);
            GUILayout.Label("英雄", itemLabelStyle, GUILayout.Height(22f));
            DrawUnitMenuGrid(heroes, campType, true);
        }
        GUILayout.EndScrollView();
        if (!string.IsNullOrEmpty(operationTip))
        {
            GUILayout.Label(operationTip, tipStyle);
        }
        GUILayout.EndVertical();
    }

    private void DrawGlobalSkillButtons()
    {
        GUILayout.Space(4f);
        GUILayout.Label("全局技能", campTitleStyle);
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("红方释放全局火球", GUILayout.Height(32f)))
        {
            CastGlobalStone(ECampType.Red);
        }
        if (GUILayout.Button("蓝方释放全局火球", GUILayout.Height(32f)))
        {
            CastGlobalStone(ECampType.Blue);
        }
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("红方释放全局箭雨", GUILayout.Height(32f)))
        {
            CastGlobalArrow(ECampType.Red);
        }
        if (GUILayout.Button("蓝方释放全局箭雨", GUILayout.Height(32f)))
        {
            CastGlobalArrow(ECampType.Blue);
        }
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("红方释放滚木奇袭", GUILayout.Height(32f)))
        {
            CastGlobalWood(ECampType.Red);
        }
        if (GUILayout.Button("蓝方释放滚木奇袭", GUILayout.Height(32f)))
        {
            CastGlobalWood(ECampType.Blue);
        }
        GUILayout.EndHorizontal();

        GUILayout.BeginHorizontal();
        if (GUILayout.Button("红方全军攻击强化", GUILayout.Height(32f)))
        {
            CastGlobalAttackBuff(ECampType.Red);
        }
        if (GUILayout.Button("蓝方全军攻击强化", GUILayout.Height(32f)))
        {
            CastGlobalAttackBuff(ECampType.Blue);
        }
        GUILayout.EndHorizontal();
    }

    private void CastGlobalStone(ECampType campType)
    {
        UnitLogicBase playerLogic = UnitManager.Instance.GetPlayerLogic(campType);
        if (playerLogic == null)
        {
            operationTip = $"{campType}玩家逻辑尚未创建。";
            return;
        }

        int damage = playerLogic.SoliderCfg.atk;
        bool castSuccess = GlobalSkillManager.Instance.ApplyGlobalStone(campType, GlobalStoneFlyObjectCfgId, GlobalStoneSkillCfgId, damage);
        if (castSuccess)
        {
            PlayRankEntranceMovie(campType);
        }
        string campName = campType == ECampType.Red ? "红方" : "蓝方";
        operationTip = castSuccess
            ? $"{campName}已释放全局火球，单发基础伤害：{damage}。"
            : $"{campName}全局火球释放失败。";
    }

    private void CastGlobalWood(ECampType campType)
    {
        int flyObjectCfgId = campType == ECampType.Red ? GlobalWoodRedFlyObjectCfgId : GlobalWoodBlueFlyObjectCfgId;
        int skillCfgId = campType == ECampType.Red ? GlobalWoodRedSkillCfgId : GlobalWoodBlueSkillCfgId;
        bool castSuccess = GlobalSkillManager.Instance.ApplyGlobalWood(campType, flyObjectCfgId, skillCfgId);
        if (castSuccess)
        {
            PlayRankEntranceMovie(campType);
        }
        string campName = campType == ECampType.Red ? "红方" : "蓝方";
        operationTip = castSuccess ? $"{campName}已释放滚木奇袭。" : $"{campName}滚木奇袭释放失败。";
    }

    private void CastGlobalArrow(ECampType campType)
    {
        int flyObjectCfgId = campType == ECampType.Red ? GlobalArrowRedFlyObjectCfgId : GlobalArrowBlueFlyObjectCfgId;
        int skillCfgId = campType == ECampType.Red ? GlobalArrowRedSkillCfgId : GlobalArrowBlueSkillCfgId;
        bool castSuccess = GlobalSkillManager.Instance.ApplyGlobalArrow(campType, flyObjectCfgId, skillCfgId);
        if (castSuccess)
        {
            PlayRankEntranceMovie(campType);
        }
        string campName = campType == ECampType.Red ? "红方" : "蓝方";
        operationTip = castSuccess ? $"{campName}已释放全局箭雨。" : $"{campName}全局箭雨释放失败。";
    }

    private void CastGlobalAttackBuff(ECampType campType)
    {
        bool castSuccess = GlobalSkillManager.Instance.ApplyCampAttackBuff(campType, GlobalSoldierBuffId);
        if (castSuccess)
        {
            PlayRankEntranceMovie(campType);
        }
        string campName = campType == ECampType.Red ? "红方" : "蓝方";
        operationTip = castSuccess ? $"{campName}已获得全军攻击强化。" : $"{campName}全军攻击强化释放失败。";
    }

    private void DrawSpawnCountInput(string label, ref string countText)
    {
        GUILayout.BeginHorizontal();
        GUILayout.Label(label, GUILayout.Width(100f));
        countText = GUILayout.TextField(countText, 5, GUILayout.Width(90f));
        GUILayout.Label($"范围 {MinSpawnCount}-{MaxSpawnCount}");
        GUILayout.EndHorizontal();
    }

    private void DrawUnitMenuGrid(List<SoldierMenuData> units, ECampType campType, bool isHero)
    {
        float cardWidth = Mathf.Max(90f, (windowRect.width - 40f) / 4f);
        float contentWidth = Mathf.Max(80f, cardWidth - 10f);
        for (int i = 0; i < units.Count; i++)
        {
            if (i % 4 == 0)
            {
                GUILayout.BeginHorizontal();
            }

            SoldierMenuData soldier = units[i];
            GUILayout.BeginVertical(GUI.skin.box, GUILayout.Width(cardWidth), GUILayout.Height(64f));
            GUILayout.Label(soldier.DisplayName, itemLabelStyle, GUILayout.Width(contentWidth), GUILayout.Height(26f));
            if (GUILayout.Button("生成", GUILayout.Width(contentWidth), GUILayout.Height(28f)))
            {
                SpawnSoldier(soldier.ConfigId, soldier.DisplayName, campType, isHero);
            }
            GUILayout.EndVertical();

            if (i % 4 == 3 || i == units.Count - 1)
            {
                GUILayout.EndHorizontal();
            }
        }
    }

    private void SpawnSoldier(int configId, string displayName, ECampType campType, bool isHero)
    {
        string countText;
        if (campType == ECampType.Red)
        {
            countText = isHero ? redHeroSpawnCountText : redSpawnCountText;
        }
        else
        {
            countText = isHero ? blueHeroSpawnCountText : blueSpawnCountText;
        }

        if (!TryGetSpawnCount(ref countText, out int spawnCount))
        {
            operationTip = $"数量必须是 {MinSpawnCount}-{MaxSpawnCount} 之间的整数。";
            return;
        }

        if (campType == ECampType.Red)
        {
            if (isHero)
            {
                redHeroSpawnCountText = countText;
            }
            else
            {
                redSpawnCountText = countText;
            }
        }
        else
        {
            if (isHero)
            {
                blueHeroSpawnCountText = countText;
            }
            else
            {
                blueSpawnCountText = countText;
            }
        }

        List<UnitLogicBase> createdUnits = BattleEngine.Instance.CreateUnit(configId, campType, spawnCount);
        PlayRankEntranceMovie(campType);
        if (isHero)
        {
            EnqueuePlayerHeroCall(configId, campType);
            CreatePlayerHeroHud(createdUnits);
        }
        else
        {
            EnqueuePlayerSoldierCall(configId, spawnCount, campType);
            CreatePlayerSoldierHud(createdUnits);
        }
        operationTip = $"已提交：{displayName} × {spawnCount}";
    }

    private void PlayRankEntranceMovie(ECampType campType)
    {
        if (BattleEngine.Instance != null && BattleEngine.Instance.IsBattleFinished)
        {
            return;
        }

        BattlePlayerManager.Instance.GetCampPlayer(campType).PlayRankEntranceMovie();
    }

    private void EnqueuePlayerSoldierCall(int soldierCfgId, int count, ECampType campType)
    {
        SoliderCfg soldierCfg = SoliderCfgConfig.Ins.SearchById(soldierCfgId);
        UnitLogicBase playerLogic = UnitManager.Instance.GetPlayerLogic(campType);
        BattlePanel.Instance?.EnqueueSoldierCall(
            campType,
            soldierCfgId,
            count,
            playerLogic != null ? playerLogic.PlayerInfo : null,
            soldierCfg != null ? soldierCfg.headImg : string.Empty);
        PlayUnitMovie(soldierCfg, campType, playerLogic != null ? playerLogic.PlayerInfo : null);
    }

    private void EnqueuePlayerHeroCall(int heroCfgId, ECampType campType)
    {
        UnitLogicBase playerLogic = UnitManager.Instance.GetPlayerLogic(campType);
        BattlePanel.Instance?.EnqueueHeroCall(campType, heroCfgId, playerLogic != null ? playerLogic.PlayerInfo : null);
        PlayUnitMovie(SoliderCfgConfig.Ins.SearchById(heroCfgId), campType, playerLogic != null ? playerLogic.PlayerInfo : null);
    }

    /// <summary>按士兵或英雄配置播放召唤视频，事件名使用 movieDes，名称使用召唤玩家。</summary>
    private void PlayUnitMovie(SoliderCfg soldierCfg, ECampType campType, BattlePlayer player)
    {
        if (soldierCfg == null || string.IsNullOrEmpty(soldierCfg.moviePath) || BattleMoviePanel.Instance == null)
        {
            return;
        }

        BattlePlayer moviePlayer = player != null ? player : BattlePlayerManager.Instance.GetCampPlayer(campType);
        BattleMoviePanel.Instance.EnqueueSoldier(soldierCfg.moviePath, soldierCfg.movieDes, moviePlayer);
    }

    private void CreatePlayerHeroHud(IList<UnitLogicBase> createdUnits)
    {
        if (createdUnits == null || BattleHUDPanel.Instance == null)
        {
            return;
        }

        for (int i = createdUnits.Count - 1; i >= 0; i--)
        {
            UnitLogicBase heroLogic = createdUnits[i];
            if (heroLogic == null || heroLogic.IsDead || heroLogic.SoliderCfg == null
                || !UnitFactory.IsHero(heroLogic.SoliderCfg.id))
            {
                continue;
            }

            BattleHUDPanel.Instance.CreateHeroHud(heroLogic);
            return;
        }
    }

    private void CreatePlayerSoldierHud(IList<UnitLogicBase> createdUnits)
    {
        if (createdUnits == null || createdUnits.Count == 0 || BattleHUDPanel.Instance == null)
        {
            return;
        }

        List<UnitLogicBase> soldierLogics = new List<UnitLogicBase>();
        BattlePlayer player = null;
        for (int i = 0; i < createdUnits.Count; i++)
        {
            UnitLogicBase soldierLogic = createdUnits[i];
            if (soldierLogic == null || soldierLogic.IsDead || soldierLogic.SoliderCfg == null
                || UnitFactory.IsHero(soldierLogic.SoliderCfg.id))
            {
                continue;
            }

            player ??= soldierLogic.PlayerInfo;
            soldierLogics.Add(soldierLogic);
        }

        if (soldierLogics.Count > 0 && player != null)
        {
            BattleHUDPanel.Instance.CreateSoldierGroupHud(soldierLogics, player);
        }
    }

    private bool TryGetSpawnCount(ref string countText, out int spawnCount)
    {
        if (!int.TryParse(countText, out spawnCount))
        {
            return false;
        }

        spawnCount = Mathf.Clamp(spawnCount, MinSpawnCount, MaxSpawnCount);
        countText = spawnCount.ToString();
        return true;
    }

    private void LoadSoldierConfigs()
    {
        redSoldiers.Clear();
        blueSoldiers.Clear();
        redHeroes.Clear();
        blueHeroes.Clear();

        try
        {
            List<SoliderCfg> configs = SoliderCfgConfig.Ins.ConfigDataList;
            for (int i = 0; i < configs.Count; i++)
            {
                SoliderCfg config = configs[i];
                if (!TryGetCampByConfigId(config.id, out ECampType campType))
                {
                    continue;
                }

                SoldierMenuData menuData = new SoldierMenuData(config.id, config.name);
                bool isHero = UnitFactory.IsHero(config.id);
                if (campType == ECampType.Red && isHero)
                {
                    redHeroes.Add(menuData);
                }
                else if (campType == ECampType.Blue && isHero)
                {
                    blueHeroes.Add(menuData);
                }
                else if (campType == ECampType.Red)
                {
                    redSoldiers.Add(menuData);
                }
                else
                {
                    blueSoldiers.Add(menuData);
                }
            }

            configLoaded = true;
        }
        catch (Exception exception)
        {
            configLoaded = false;
            Debug.LogError($"读取 SoliderCfg.json 失败：{exception}");
        }
    }

    private bool TryGetCampByConfigId(int configId, out ECampType campType)
    {
        campType = ECampType.Red;

        if (configId >= 100 && configId < 200
            || configId >= 1000 && configId < 2000
            || configId >= 10000 && configId < 20000)
        {
            campType = ECampType.Red;
            return true;
        }

        if (configId >= 200 && configId < 300
            || configId >= 2000 && configId < 3000
            || configId >= 20000 && configId < 30000)
        {
            campType = ECampType.Blue;
            return true;
        }

        return false;
    }

    private void EnsureStyles()
    {
        if (campTitleStyle != null)
        {
            return;
        }

        campTitleStyle = new GUIStyle(GUI.skin.label)
        {
            fontSize = 17,
            fontStyle = FontStyle.Bold
        };
        itemLabelStyle = new GUIStyle(GUI.skin.label)
        {
            alignment = TextAnchor.MiddleCenter,
            clipping = TextClipping.Clip
        };
        tipStyle = new GUIStyle(GUI.skin.label)
        {
            normal =
            {
                textColor = Color.yellow
            }
        };
    }

    private sealed class SoldierMenuData
    {
        public readonly int ConfigId;
        public readonly string DisplayName;

        public SoldierMenuData(int configId, string soldierName)
        {
            ConfigId = configId;
            DisplayName = $"{configId}  {soldierName}";
        }
    }
}
