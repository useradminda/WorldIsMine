using UnityEngine;

public class BattleChatSendGiftPanel : MonoBehaviour
{
    public static BattleChatSendGiftPanel Instance { get; private set; }

    [SerializeField] private BattleChatSendGiftItem chatGiftItemPrefab;
    [SerializeField] private Transform chatGiftRoot;

    private bool nextSimulateUseRed = true;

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
        CreateChatGift(player, giftCfgId, count);
        BattlePanel.Instance?.EnqueuePlayerSendGift(campType, player, giftCfgId, count);
        BattlePlayerGiftManager.Instance.ApplyGift(player, campType, giftCfgId, count);
    }

    private void CreateChatGift(BattlePlayer player, int giftCfgId, int giftCount)
    {
        BattleChatSendGiftItem item = Instantiate(chatGiftItemPrefab, chatGiftRoot);
        item.gameObject.SetActive(true);
        item.SetData(player.Name, giftCfgId, giftCount);
    }

}
