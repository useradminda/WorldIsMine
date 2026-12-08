using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 聊天区里的一条模拟送礼。
/// 挂在聊天送礼条目预制体上，显示送礼玩家名称，以及礼物图片和乘号数量。
/// </summary>
public class BattleChatSendGiftItem : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private RawImage giftImage;
    [SerializeField] private TextMeshProUGUI giftCountText;

    /// <summary>显示一条聊天送礼。礼物表未接入时不加载礼物图片。</summary>
    public void SetData(string playerName, int giftCfgId, int giftCount)
    {
        if (playerNameText != null)
        {
            playerNameText.text = playerName ?? string.Empty;
        }

        if (giftImage != null)
        {
            giftImage.texture = null;
        }

        if (giftCountText != null)
        {
            giftCountText.text = $"x{giftCount}";
        }
    }
}
