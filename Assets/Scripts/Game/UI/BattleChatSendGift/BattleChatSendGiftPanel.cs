using System.Collections.Generic;
using UnityEngine;
using WorldIsMine.Net.Platform;

public class BattleChatSendGiftPanel : MonoBehaviour
{
    public static BattleChatSendGiftPanel Instance { get; private set; }

    [SerializeField] private BattleChatSendGiftItem chatGiftItemPrefab;
    [SerializeField] private Transform chatGiftRoot;

    private bool nextSimulateUseRed = true;
    private readonly Queue<BattleChatSendGiftItem> liveItems = new Queue<BattleChatSendGiftItem>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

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

    /// <summary>复用现有聊天面板呈现真实互动，避免重复触发模拟入账和刷兵。</summary>
    public bool TryShowLive(LiveInteraction message)
    {
        if (chatGiftRoot == null || chatGiftItemPrefab == null || !chatGiftRoot.gameObject.activeInHierarchy)
            return false;
        BattleChatSendGiftItem item = liveItems.Count >= 24 ? liveItems.Dequeue() : null;
        if (item == null)
            item = CreateChatItem();
        else
        {
            item.transform.SetAsLastSibling();
            item.gameObject.SetActive(true);
        }
        liveItems.Enqueue(item);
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
                    item.SetComment(name, $"送出了礼物 ×{message.Count}");
                break;
            case InteractionKind.Visitor:
                item.SetComment(name, "直播间互动");
                break;
        }
        return true;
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
