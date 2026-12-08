using System.Collections.Generic;
using ZTools;

/// <summary>
/// 本场玩家送礼管理器。
/// 由玩法侧在收到送礼后调用，把送礼额度记到玩家身上，并同步计入充值以刷新送礼排行。
/// </summary>
public sealed class BattlePlayerGiftManager : Singleton<BattlePlayerGiftManager>
{
    private readonly HashSet<string> recordedEventIds = new HashSet<string>();

    /// <summary>清空本场已处理的送礼事件，供新一局重新累计。</summary>
    public void Reset()
    {
        recordedEventIds.Clear();
    }

    /// <summary>记录一次玩家送礼。同一事件号只记一次，礼物价值按单价乘以数量累计。</summary>
    public void RecordGift(ulong playerId, long giftValue, int giftCount, string eventId)
    {
        if (!string.IsNullOrEmpty(eventId) && recordedEventIds.Contains(eventId))
        {
            return;
        }

        if (giftValue <= 0 || playerId > int.MaxValue)
        {
            return;
        }

        BattlePlayer player = BattlePlayerManager.Instance.GetPlayer((int)playerId);
        if (player == null)
        {
            return;
        }

        if (!string.IsNullOrEmpty(eventId))
        {
            recordedEventIds.Add(eventId);
        }

        int count = giftCount > 0 ? giftCount : 1;
        long total = giftValue * count;
        if (total > int.MaxValue)
        {
            total = int.MaxValue;
        }

        int amount = (int)total;
        player.AddGiftValue(amount);
        BattlePlayerManager.Instance.RecordRecharge(player, amount);
    }
}
