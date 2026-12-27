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
    private TextMeshProUGUI liveText;
    private string requiredGiftPrefix;
    private string requiredAction;
    private string requiredGiftName;
    private string requiredCount;

    /// <summary>在帧末核实本条文本已参与绘制，且整行在滚动视口的上下边界内。</summary>
    public bool IsVisibleIn(RectTransform viewport)
    {
        if (!isActiveAndEnabled || viewport == null) return false;
        if (requiredCount != null)
        {
            if (!VisibleText(actionText, requiredAction, viewport) ||
                !VisibleText(giftNameText, requiredGiftName, viewport) ||
                !VisibleText(giftCountText, requiredCount, viewport)) return false;
        }
        else if (!VisibleText(liveText, requiredGiftPrefix, viewport)) return false;
        var row = (RectTransform)transform;
        Rect bounds = row.rect;
        Vector3 center = viewport.InverseTransformPoint(row.TransformPoint(bounds.center));
        Vector3 halfHeight = viewport.InverseTransformVector(row.TransformVector(Vector3.up * (bounds.height / 2)));
        Rect view = viewport.rect;
        return center.x >= view.xMin && center.x <= view.xMax && halfHeight.y > 0 &&
            center.y - halfHeight.y >= view.yMin - 0.5f && center.y + halfHeight.y <= view.yMax + 0.5f;
    }

    /// <summary>省略号也占字符位，滚动遮罩还可能只裁掉末位。核实要求的字形及实际绘制范围。</summary>
    private static bool VisibleText(TextMeshProUGUI label, string required, RectTransform viewport)
    {
        if (label == null || !label.isActiveAndEnabled || label.canvas == null ||
            !label.canvas.isActiveAndEnabled || label.canvasRenderer.cull ||
            label.canvasRenderer.GetInheritedAlpha() <= 0 || label.textInfo.characterCount == 0)
            return false;
        if (required == null) return true;
        TMP_TextInfo info = label.textInfo;
        if (required.Length == 0 || info.characterCount < required.Length) return false;
        var toView = viewport.worldToLocalMatrix * label.transform.localToWorldMatrix;
        Rect view = viewport.rect;
        for (int i = 0; i < required.Length; i++)
        {
            TMP_CharacterInfo glyph = info.characterInfo[i];
            if (glyph.character != required[i]) return false;
            if (required[i] == ' ') continue;
            if (!glyph.isVisible) return false;
            var mesh = info.meshInfo[glyph.materialReferenceIndex];
            int start = glyph.vertexIndex;
            if (mesh.colors32[start].a == 0) return false;
            Vector3 min = toView.MultiplyPoint3x4(mesh.vertices[start]);
            Vector3 max = toView.MultiplyPoint3x4(mesh.vertices[start + 2]);
            if (min.x >= max.x || min.y >= max.y || min.x < view.xMin - 0.5f || max.x > view.xMax + 0.5f ||
                min.y < view.yMin - 0.5f || max.y > view.yMax + 0.5f) return false;
        }
        return true;
    }

    /// <summary>在独立评论文本中显示玩家和指令，未绑定新节点的旧模板沿用玩家名文本。</summary>
    public void SetComment(string playerName, string comment)
    {
        requiredGiftPrefix = null;
        liveText = commentText != null ? commentText : playerNameText;
        liveText.text = $"{playerName}：{comment}";
        SetGiftVisible(false);
    }

    /// <summary>SDK 先到时让送礼动作和数量占用行首，昵称在末尾按实际行宽省略。沿用礼物数量节点的 x 字形。</summary>
    public void SetGiftNotice(string playerName, int count)
    {
        requiredGiftPrefix = $"送出了礼物 x{count}";
        liveText = commentText != null ? commentText : playerNameText;
        liveText.text = $"{requiredGiftPrefix}  {playerName}";
        SetGiftVisible(false);
    }

    /// <summary>评论与送礼共用聊天背景，两种文本和礼物组件分开显示。</summary>
    private void SetGiftVisible(bool visible)
    {
        if (!visible) requiredCount = null;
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
        requiredGiftPrefix = null;
        SetGiftVisible(true);
        liveText = giftNameText != null ? giftNameText : playerNameText;
        GiftCfg giftCfg = GiftCfgConfig.Ins.SearchById(giftCfgId);
        requiredAction = giftCfgId == LikeGiftId ? "免费" : "送出";
        requiredGiftName = giftCfg?.name ?? string.Empty;
        requiredCount = $"x{giftCount}";
        if (actionText != null)
        {
            actionText.text = requiredAction;
        }
        if (playerNameText != null)
        {
            playerNameText.text = playerName ?? string.Empty;
        }

        if (giftNameText != null)
        {
            giftNameText.text = requiredGiftName;
        }

        if (giftImage != null)
        {
            giftImage.texture = giftCfg != null && !string.IsNullOrEmpty(giftCfg.Img)
                ? UITextureFactory.Load(giftCfg.Img)
                : null;
        }

        if (giftCountText != null)
        {
            giftCountText.text = requiredCount;
        }

        // 使用行模板的现有起点。昵称到动作前省略，礼物名与完整数量各自在图标两侧缩放。
        if (actionText == null || playerNameText == null || giftImage == null ||
            giftNameText == null || giftCountText == null) return;
        Rect row = ((RectTransform)transform).rect;
        float actionWidth = actionText.GetPreferredValues(requiredAction).x + 4;
        actionText.rectTransform.sizeDelta = new Vector2(actionWidth, row.height);
        FitColumn(playerNameText, actionText.rectTransform.anchoredPosition.x - actionWidth / 2, row.height, false);
        FitColumn(giftNameText, giftImage.rectTransform.anchoredPosition.x + giftImage.rectTransform.rect.xMin, row.height, true);
        FitColumn(giftCountText, row.xMax - 8, row.height, true);
    }

    private static void FitColumn(TextMeshProUGUI text, float right, float height, bool shrink)
    {
        var rect = text.rectTransform;
        rect.pivot = new Vector2(0, 0.5f);
        rect.sizeDelta = new Vector2(Mathf.Max(1, right - rect.anchoredPosition.x - 4), height);
        text.textWrappingMode = TextWrappingModes.NoWrap;
        text.overflowMode = TextOverflowModes.Ellipsis;
        if (!shrink || text.enableAutoSizing) return;
        text.fontSizeMax = text.fontSize;
        text.fontSizeMin = 12;
        text.enableAutoSizing = true;
    }
}
