using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 战场信息总界面。战斗中查看玩家和英雄信息时使用，开发者挂到信息界面根节点，并挂上关闭按钮和两个子界面。
/// </summary>
public class BattleInformationPanel : MonoBehaviour
{
    public static BattleInformationPanel Instance { get; private set; }

    [SerializeField] private Button closeButton;
    [SerializeField] private PlayerInfoPanel playerInfoPanel;
    [SerializeField] private HeroInfoPanel heroInfoPanel;

    /// <summary>
    /// 建立单例并绑定关闭按钮。
    /// </summary>
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        closeButton.onClick.RemoveAllListeners();
        closeButton.onClick.AddListener(Close);
    }

    /// <summary>
    /// 释放单例。
    /// </summary>
    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>
    /// 打开信息界面，并写入当前玩家和英雄。
    /// </summary>
    public void Show(BattlePlayer player, UnitLogicBase hero)
    {
        gameObject.SetActive(true);
        playerInfoPanel.SetPlayerInfo(player);
        heroInfoPanel.SetHeroInfo(hero);
    }

    /// <summary>
    /// 关闭信息界面。
    /// </summary>
    public void Close()
    {
        gameObject.SetActive(false);
    }
}
