using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BattleChatSendGiftItem : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private TextMeshProUGUI giftNameText;
    [SerializeField] private RawImage giftImage;
    [SerializeField] private TextMeshProUGUI giftCountText;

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
