using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BattleChatSendGiftItem : MonoBehaviour
{
    private const int LikeGiftId = 10;

    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private TextMeshProUGUI commentText;
    [SerializeField] private TextMeshProUGUI actionText;
    [SerializeField] private TextMeshProUGUI giftNameText;
    [SerializeField] private RawImage giftImage;
    [SerializeField] private TextMeshProUGUI giftCountText;

    /// <summary>在独立评论文本中显示玩家和指令，未绑定新节点的旧模板沿用玩家名文本。</summary>
    public void SetComment(string playerName, string comment)
    {
        TextMeshProUGUI text = commentText != null ? commentText : playerNameText;
        text.text = $"{playerName}：{comment}";
        SetGiftVisible(false);
    }

    /// <summary>评论与送礼共用聊天背景，两种文本和礼物组件分开显示。</summary>
    private void SetGiftVisible(bool visible)
    {
        if (commentText != null)
        {
            commentText.gameObject.SetActive(!visible);
            playerNameText.gameObject.SetActive(visible);
        }
        actionText?.gameObject.SetActive(visible);
        giftNameText?.gameObject.SetActive(visible);
        giftImage?.gameObject.SetActive(visible);
        giftCountText?.gameObject.SetActive(visible);
    }

    /// <summary>按礼物表显示送礼或免费点赞的玩家名、动作、图标和数量。</summary>
    public void SetData(string playerName, int giftCfgId, int giftCount)
    {
        SetGiftVisible(true);
        GiftCfg giftCfg = GiftCfgConfig.Ins.SearchById(giftCfgId);
        if (actionText != null)
        {
            actionText.text = giftCfgId == LikeGiftId ? "免费" : "送出";
        }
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
