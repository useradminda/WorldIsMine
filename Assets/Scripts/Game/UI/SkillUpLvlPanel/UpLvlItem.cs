using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 英雄升级提示的显示组件。
/// 组件只负责显示英雄头像、玩家头像、玩家名称、击杀数和当前等级，不负责队列和计时。
/// </summary>
public class UpLvlItem : MonoBehaviour
{
    [SerializeField] private RawImage heroIcon;
    [SerializeField] private RawImage playerAvatar;
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private TextMeshProUGUI heroLevelText;
    [SerializeField] private TextMeshProUGUI killCountText;

    /// <summary>设置英雄升级提示的英雄头像、玩家头像、玩家名称、等级和英雄击杀数。</summary>
    public void SetData(SoliderCfg heroCfg, string playerName, int heroLevel, int killCount, string avatarAddress)
    {
        if (heroIcon != null)
        {
            heroIcon.texture = heroCfg != null ? UITextureFactory.Load(heroCfg.headImg) : null;
        }

        if (playerAvatar != null)
        {
            playerAvatar.texture = string.IsNullOrEmpty(avatarAddress) ? null : UITextureFactory.Load(avatarAddress);
        }

        if (playerNameText != null)
        {
            playerNameText.text = playerName ?? string.Empty;
        }

        if (heroLevelText != null)
        {
            heroLevelText.text = heroLevel.ToString();
        }

        if (killCountText != null)
        {
            killCountText.text = $"击杀{killCount}！";
        }
    }

    /// <summary>清理当前升级提示内容。</summary>
    public void ClearData()
    {
        SetData(null, string.Empty, 0, 0, string.Empty);
        if (killCountText != null)
        {
            killCountText.text = string.Empty;
        }
    }
}
