using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BattleChatSendGiftItem : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private TextMeshProUGUI giftNameText;
    [SerializeField] private RawImage giftImage;
    [SerializeField] private TextMeshProUGUI giftCountText;

    /// <summary>按礼物表填写玩家名、礼物名、礼物图和数量。</summary>
    public void SetData(string playerName, int giftCfgId, int giftCount)
    {
        GiftCfg giftCfg = GiftCfgConfig.Ins.SearchById(giftCfgId);
        if (playerNameText != null)
        {
            playerNameText.text = playerName ?? string.Empty;
        }

        if (giftNameText != null)
        {
            giftNameText.text = giftCfg != null ? giftCfg.name : string.Empty;
        }

        if (giftImage != null)
        {
            giftImage.texture = giftCfg != null && !string.IsNullOrEmpty(giftCfg.Img)
                ? UITextureFactory.Load(giftCfg.Img)
                : null;
        }

        if (giftCountText != null)
        {
            giftCountText.text = $"x{giftCount}";
        }
    }
}
