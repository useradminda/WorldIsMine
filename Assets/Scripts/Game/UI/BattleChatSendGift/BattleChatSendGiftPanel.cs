using System.Collections.Generic;
using UnityEngine;
using WorldIsMine.Net.Platform;

public class BattleChatSendGiftPanel : MonoBehaviour
{
    public static BattleChatSendGiftPanel Instance { get; private set; }

    [SerializeField] private BattleChatSendGiftItem chatGiftItemPrefab;
    [SerializeField] private Transform chatGiftRoot;

    private bool nextSimulateUseRed = true;
    private readonly Queue<(string GiftId, BattleChatSendGiftItem Item)> liveItems =
        new Queue<(string, BattleChatSendGiftItem)>();
    private readonly Stack<BattleChatSendGiftItem> spareItems = new Stack<BattleChatSendGiftItem>();
    private readonly Dictionary<(InteractionKind, string), BattleChatSendGiftItem> frameItems =
        new Dictionary<(InteractionKind, string), BattleChatSendGiftItem>();

    /// <summary>注册当前战斗的聊天面板。</summary>
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    /// <summary>仅清除当前场景自己的面板引用。</summary>
    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>交替为双方模拟送礼，供本地演示使用。</summary>
    public void SimulateSendGift(int giftCfgId)
    {
        ECampType campType = nextSimulateUseRed ? ECampType.Red : ECampType.Blue;
        nextSimulateUseRed = !nextSimulateUseRed;
        SimulateSendGift(giftCfgId, campType, 1);
    }

    /// <summary>用阵营默认玩家模拟一次送礼。</summary>
    public void SimulateSendGift(int giftCfgId, ECampType campType, int giftCount)
    {
        SimulateSendGift(BattlePlayerManager.Instance.GetCampPlayer(campType), campType, giftCfgId, giftCount);
    }

    /// <summary>用指定玩家模拟一次送礼，并弹出该阵营的送礼详情。</summary>
    public void SimulateSendGift(BattlePlayer player, ECampType campType, int giftCfgId, int giftCount)
    {
        int count = giftCount > 0 ? giftCount : 1;
        CreateChatItem().SetData(player.Name, giftCfgId, count);
        BattlePanel.Instance?.EnqueuePlayerSendGift(campType, player, giftCfgId, count);
        BattlePlayerGiftManager.Instance.ApplyGift(player, campType, giftCfgId, count);
    }

    /// <summary>向聊天列表追加普通评论，不触发送礼播报和召唤结算。</summary>
    public void ShowComment(string playerName, string comment)
    {
        CreateChatItem().SetComment(playerName, comment);
    }

    /// <summary>滚动查看历史时暂停追加，已完成礼物大量积压才恢复到底部。仅分配视口内完整的行。</summary>
    public bool TryShowLive(LiveInteraction message)
    {
        if (!(chatGiftRoot is RectTransform content) || !content.gameObject.activeInHierarchy ||
            !(content.parent is RectTransform viewport) || chatGiftItemPrefab == null ||
            !(chatGiftItemPrefab.transform is RectTransform template))
            return false;
        float height = template.rect.height;
        if (height <= 0 || (frameItems.Count + 1) * height > viewport.rect.height)
            return false;
        if (Mathf.Abs(content.anchoredPosition.y) > 0.5f)
        {
            if (!message.ReturnToLatest) return false;
            // 内容和视口均按底边对齐。拖动或惯性导致再次离开视口时，由帧末检测决定重试。
            content.anchoredPosition = new Vector2(content.anchoredPosition.x, 0);
        }

        // 核实前独占该节点，已进入本帧的行不能被后面的消息覆盖。
        BattleChatSendGiftItem item = message.CorrectsGift ? TakePreviousGift(message.Id) : null;
        if (item == null)
            item = spareItems.Count > 0 ? spareItems.Pop() :
                liveItems.Count + frameItems.Count >= 24 ? liveItems.Dequeue().Item : null;
        if (item == null)
            item = CreateChatItem();
        else
        {
            item.transform.SetAsLastSibling();
            item.gameObject.SetActive(true);
        }
        frameItems.Add((message.Kind, message.Id), item);
        string name = SafeText(message.Name, 30);
        switch (message.Kind)
        {
            case InteractionKind.Comment:
                item.SetComment(name, SafeText(message.Content, 96));
                break;
            case InteractionKind.Like:
                item.SetComment(name, $"点了 {message.Count} 个赞");
                break;
            case InteractionKind.Gift:
                if (message.GiftId > 0 && GiftCfgConfig.Ins.SearchById(message.GiftId) != null)
                    item.SetData(name, message.GiftId, message.Count);
                else
                    item.SetGiftNotice(name, message.Count);
                break;
            case InteractionKind.Visitor:
                item.SetComment(name, "直播间互动");
                break;
        }
        return true;
    }

    /// <summary>数量有变时复用原来的聊天行。已被回收的旧行按新数量重新显示。</summary>
    private BattleChatSendGiftItem TakePreviousGift(string id)
    {
        BattleChatSendGiftItem found = null;
        for (int left = liveItems.Count; left > 0; --left)
        {
            var row = liveItems.Dequeue();
            if (found == null && row.GiftId == id) found = row.Item;
            else liveItems.Enqueue(row);
        }
        return found;
    }

    /// <summary>帧末确认消息仍在遮罩内。隐藏或被裁掉的行回收，下次重试不会生成重复内容。</summary>
    public bool FinishLive(InteractionKind kind, string id)
    {
        var key = (kind, id);
        if (!frameItems.TryGetValue(key, out BattleChatSendGiftItem item)) return false;
        frameItems.Remove(key);
        if (item == null) return false;
        if (isActiveAndEnabled && chatGiftRoot != null && item.transform.parent == chatGiftRoot &&
            chatGiftRoot.parent is RectTransform viewport && item.IsVisibleIn(viewport))
        {
            liveItems.Enqueue((kind == InteractionKind.Gift ? id : null, item));
            return true;
        }
        item.gameObject.SetActive(false);
        spareItems.Push(item);
        return false;
    }

    /// <summary>展示观众输入前移除换行和富文本标签起始符，不让内容改变界面布局。</summary>
    private static string SafeText(string text, int limit)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        if (text.Length > limit)
            text = text.Substring(0, char.IsHighSurrogate(text[limit - 1]) ? limit - 1 : limit);
        return text.Replace('<', '＜').Replace('\\', '＼').Replace('\n', ' ').Replace('\r', ' ');
    }

    /// <summary>在同一个聊天列表末尾创建评论或送礼条目。</summary>
    private BattleChatSendGiftItem CreateChatItem()
    {
        BattleChatSendGiftItem item = Instantiate(chatGiftItemPrefab, chatGiftRoot);
        item.gameObject.SetActive(true);
        return item;
    }

}
