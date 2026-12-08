using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 本场玩家送礼排行的单条显示。
/// 挂在红方或蓝方玩家信息条目上，只显示玩家头像、名称和胜点。
/// </summary>
public class BattlePlayerGiftSortItem : MonoBehaviour
{
    [SerializeField] private RawImage playerAvatar;
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private TextMeshProUGUI winPointText;

    /// <summary>显示一名已入场玩家的头像、名称和胜点。</summary>
    public void SetData(BattlePlayer player)
    {
        if (playerAvatar != null)
        {
            playerAvatar.texture = string.IsNullOrEmpty(player.AvatarAddress)
                ? null
                : UITextureFactory.Load(player.AvatarAddress);
        }

        if (playerNameText != null)
        {
            playerNameText.text = player.Name;
        }

        if (winPointText != null)
        {
            winPointText.text = player.VictoryPoint.ToString();
        }

        gameObject.SetActive(true);
    }

    /// <summary>清空并隐藏当前条目。</summary>
    public void ClearData()
    {
        if (playerAvatar != null)
        {
            playerAvatar.texture = null;
        }

        if (playerNameText != null)
        {
            playerNameText.text = string.Empty;
        }

        if (winPointText != null)
        {
            winPointText.text = string.Empty;
        }

        gameObject.SetActive(false);
    }
}
