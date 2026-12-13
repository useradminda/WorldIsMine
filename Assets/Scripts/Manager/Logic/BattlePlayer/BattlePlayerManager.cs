using System.Collections.Generic;
using ZTools;

public sealed class BattlePlayerManager : Singleton<BattlePlayerManager>
{
    private readonly Dictionary<int, BattlePlayer> playerMap = new Dictionary<int, BattlePlayer>();
    private BattlePlayer redPlayer;
    private BattlePlayer bluePlayer;

    public BattlePlayer RedPlayer => redPlayer ?? (redPlayer = CreateDefaultPlayer(ECampType.Red));

    public BattlePlayer BluePlayer => bluePlayer ?? (bluePlayer = CreateDefaultPlayer(ECampType.Blue));

    public BattlePlayer GetCampPlayer(ECampType campType)
    {
        return campType == ECampType.Red ? RedPlayer : BluePlayer;
    }

    public BattlePlayer GetPlayer(int uid)
    {
        playerMap.TryGetValue(uid, out BattlePlayer player);
        return player;
    }

    public BattlePlayer CreatePlayerAndJoinCamp(int uid, string name, string avatarAddress, ECampType campType)
    {
        BattlePlayer player = GetPlayer(uid);
        if (player != null && !player.TryMarkCampEntered())
        {
            return player;
        }

        if (player == null)
        {
            player = new BattlePlayer(uid, name, avatarAddress, 0, new BattleFormationInfo(campType));
            player.TryMarkCampEntered();
            RegisterPlayer(player);
        }
        else
        {
            player.SetProfile(name, avatarAddress);
            player.SetFormationInfo(new BattleFormationInfo(campType));
        }

        BattlePanel.Instance?.EnqueuePlayerEnter(campType, player);
        BattlePanel.Instance?.RefreshPlayerGiftSort();
        player.PlayRankEntranceMovie();
        return player;
    }

    public void RegisterPlayer(BattlePlayer player)
    {
        playerMap[player.UId] = player;
    }

    public void SetCampPlayer(ECampType campType, BattlePlayer player)
    {
        RegisterPlayer(player);
        if (campType == ECampType.Red)
        {
            redPlayer = player;
        }
        else
        {
            bluePlayer = player;
        }
    }

    public void Reset()
    {
        foreach (BattlePlayer player in playerMap.Values)
        {
            player.ResetRankEntranceMovie();
            player.ResetCampEntered();
        }

        BattlePlayerGiftManager.Instance.Reset();

        playerMap.Clear();
        redPlayer = null;
        bluePlayer = null;
    }

    public List<BattlePlayer> GetAllPlayers()
    {
        return new List<BattlePlayer>(playerMap.Values);
    }

    public void RecordRecharge(BattlePlayer player, int amount)
    {
        if (player == null || amount <= 0)
        {
            return;
        }

        player.AddRechargeCount(amount);
        BattlePanel.Instance?.RefreshPlayerGiftSort();
    }

    private BattlePlayer CreateDefaultPlayer(ECampType campType)
    {
        int uid = campType == ECampType.Red ? 30001 : 30002;
        string name = campType == ECampType.Red ? "玩家A" : "玩家B";
        BattlePlayer player = new BattlePlayer(uid, name, string.Empty, 0, new BattleFormationInfo(campType));
        RegisterPlayer(player);
        return player;
    }
}
