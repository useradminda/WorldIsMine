using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 左右两侧弹出的单条送礼详情。
/// 挂在红方或蓝方送礼节点上，显示送礼人名称、头像、礼物图片和礼物数量。
/// </summary>
public class PlayerSendGiftItem : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private RawImage playerAvatar;
    [SerializeField] private RawImage giftImage;
    [SerializeField] private TextMeshProUGUI giftCountText;

    /// <summary>显示一名玩家送出的礼物。礼物表未接入时不加载礼物图片。</summary>
    public void SetData(BattlePlayer player, int giftCfgId, int giftCount)
    {
        if (playerNameText != null)
        {
            playerNameText.text = player.Name;
        }

        if (playerAvatar != null)
        {
            playerAvatar.texture = string.IsNullOrEmpty(player.AvatarAddress)
                ? null
                : UITextureFactory.Load(player.AvatarAddress);
        }

        if (giftImage != null)
        {
            giftImage.texture = null;
        }

        if (giftCountText != null)
        {
            giftCountText.text = $"x{giftCount}";
        }

        gameObject.SetActive(true);
    }

    /// <summary>清空并隐藏当前送礼详情。</summary>
    public void ClearData()
    {
        if (playerNameText != null)
        {
            playerNameText.text = string.Empty;
        }

        if (playerAvatar != null)
        {
            playerAvatar.texture = null;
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
