using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 聊天区里的一条模拟送礼。
/// 挂在聊天送礼条目预制体上，显示送礼玩家名称、礼物名称、礼物图片和乘号数量。
/// </summary>
public class BattleChatSendGiftItem : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private TextMeshProUGUI giftNameText;
    [SerializeField] private RawImage giftImage;
    [SerializeField] private TextMeshProUGUI giftCountText;

    /// <summary>显示一条聊天送礼。礼物表未接入时不加载礼物图片，名称先显示配置编号。</summary>
    public void SetData(string playerName, int giftCfgId, int giftCount)
    {
        if (playerNameText != null)
        {
            playerNameText.text = playerName ?? string.Empty;
        }

        if (giftNameText != null)
        {
            giftNameText.text = giftCfgId.ToString();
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
