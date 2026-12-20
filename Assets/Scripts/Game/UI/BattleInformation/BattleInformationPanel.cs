using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 玩家与武将信息总界面。仅需玩家记录和武将编号，不要求战场已创建。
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

    /// <summary>按玩家和武将配置编号打开养成界面，未召唤或未进入战斗时也可以使用。</summary>
    public void Show(BattlePlayer player, int heroCfgId)
    {
        if (!heroInfoPanel.SetHeroInfo(player, heroCfgId))
        {
            Close();
            return;
        }
        gameObject.SetActive(true);
        playerInfoPanel.SetPlayerInfo(player);
    }

    /// <summary>关闭信息界面。</summary>
    public void Close()
    {
        gameObject.SetActive(false);
    }
}
