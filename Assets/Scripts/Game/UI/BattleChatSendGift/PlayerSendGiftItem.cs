using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class PlayerSendGiftItem : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private RawImage playerAvatar;
    [SerializeField] private RawImage giftImage;
    [SerializeField] private TextMeshProUGUI giftCountText;

    public void SetData(BattlePlayer player, int giftCfgId, int giftCount)
    {
        GiftCfg giftCfg = GiftCfgConfig.Ins.SearchById(giftCfgId);
        if (playerNameText != null)
        {
            playerNameText.text = player.Name;
        }

        if (playerAvatar != null)
        {
            //playerAvatar.texture = string.IsNullOrEmpty(player.AvatarAddress)
            //    ? null
            //    : UITextureFactory.Load(player.AvatarAddress);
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

        gameObject.SetActive(true);
    }

    public void ClearData()
    {
        if (playerNameText != null)
        {
            playerNameText.text = string.Empty;
        }

        if (playerAvatar != null)
        {
            //playerAvatar.texture = null;
        }

        if (giftImage != null)
        {
            giftImage.texture = null;
        }

        if (giftCountText != null)
        {
            giftCountText.text = string.Empty;
        }

        gameObject.SetActive(false);
    }
}
