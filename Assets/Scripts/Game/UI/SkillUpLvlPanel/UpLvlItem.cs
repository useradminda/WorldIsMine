using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class UpLvlItem : MonoBehaviour
{
    [SerializeField] private RawImage heroIcon;
    [SerializeField] private RawImage playerAvatar;
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private TextMeshProUGUI heroLevelText;
    [SerializeField] private TextMeshProUGUI killCountText;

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

    public void ClearData()
    {
        SetData(null, string.Empty, 0, 0, string.Empty);
        if (killCountText != null)
        {
            killCountText.text = string.Empty;
        }
    }
}
