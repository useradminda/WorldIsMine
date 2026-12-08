using UnityEngine;

/// <summary>
/// 聊天区模拟送礼面板。
/// 挂在审核用聊天界面上，每次模拟送礼生成一条聊天记录，并通知左右两侧弹出送礼详情。
/// </summary>
public class BattleChatSendGiftPanel : MonoBehaviour
{
    public static BattleChatSendGiftPanel Instance { get; private set; }

    [SerializeField] private BattleChatSendGiftItem chatGiftItemPrefab;
    [SerializeField] private Transform chatGiftRoot;
    [SerializeField] private BattlePlayerSendGiftPanel playerSendGiftPanel;

    private bool nextSimulateUseRed = true;

    /// <summary>注册聊天送礼面板单例。</summary>
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    /// <summary>销毁时清理单例。</summary>
    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>按礼物配置编号模拟一次送礼，红蓝轮流，数量为 1。礼物表接入前只保存编号。</summary>
    public void SimulateSendGift(int giftCfgId)
    {
        ECampType campType = nextSimulateUseRed ? ECampType.Red : ECampType.Blue;
        nextSimulateUseRed = !nextSimulateUseRed;
        SimulateSendGift(giftCfgId, campType, 1);
    }

    /// <summary>按礼物配置编号、阵营和数量模拟一次送礼，并弹出该阵营的送礼详情。</summary>
    public void SimulateSendGift(int giftCfgId, ECampType campType, int giftCount)
    {
        int count = giftCount > 0 ? giftCount : 1;
        BattlePlayer player = BattlePlayerManager.Instance.GetCampPlayer(campType);
        CreateChatGift(player, giftCfgId, count);
        if (playerSendGiftPanel != null)
        {
            playerSendGiftPanel.EnqueueGift(campType, player, giftCfgId, count);
        }
    }

    /// <summary>在聊天根节点下生成一条送礼记录。</summary>
    private void CreateChatGift(BattlePlayer player, int giftCfgId, int giftCount)
    {
        BattleChatSendGiftItem item = Instantiate(chatGiftItemPrefab, chatGiftRoot);
        item.SetData(player.Name, giftCfgId, giftCount);
    }

    /// <summary>清空左右两侧弹出的送礼详情。已生成的聊天记录保留。</summary>
    public void ClearSideGifts()
    {
        if (playerSendGiftPanel != null)
        {
            playerSendGiftPanel.ClearBattle();
        }
    }
}
