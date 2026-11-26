using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 英雄升级提示的显示组件。
/// 组件只负责显示英雄头像、玩家名称和当前等级，不负责队列和计时。
/// </summary>
public class UpLvlItem : MonoBehaviour
{
    [SerializeField] private RawImage heroIcon;
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private TextMeshProUGUI heroLevelText;

    /// <summary>设置英雄升级提示的头像、玩家名称和等级。</summary>
    public void SetData(SoliderCfg heroCfg, string playerName, int heroLevel)
    {
        if (heroIcon != null)
        {
            heroIcon.texture = heroCfg != null ? UITextureFactory.Load(heroCfg.headImg) : null;
        }

        if (playerNameText != null)
        {
            playerNameText.text = playerName ?? string.Empty;
        }

        if (heroLevelText != null)
        {
            heroLevelText.text = heroLevel.ToString();
        }
    }

    /// <summary>清理当前升级提示内容。</summary>
    public void ClearData()
    {
        SetData(null, string.Empty, 0);
    }
}
