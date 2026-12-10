using System.Collections.Generic;
using ZTools;

public sealed class BattlePlayerGiftManager : Singleton<BattlePlayerGiftManager>
{
    private readonly HashSet<string> recordedEventIds = new HashSet<string>();

    public void Reset()
    {
        recordedEventIds.Clear();
    }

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
