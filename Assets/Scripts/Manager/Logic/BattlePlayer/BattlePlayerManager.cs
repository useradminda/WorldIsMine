using System.Collections.Generic;
using ZTools;

public sealed class BattlePlayerManager : Singleton<BattlePlayerManager>
{
    private readonly Dictionary<ulong, BattlePlayer> playerMap = new Dictionary<ulong, BattlePlayer>();
    // 玩家资料和养成跨局保留，playerMap 只收录当前对局的玩家。
    private readonly Dictionary<ulong, BattlePlayer> profilesByUid = new Dictionary<ulong, BattlePlayer>();
    private readonly HashSet<(ulong playerUid, int heroCfgId)> summonedHeroes = new HashSet<(ulong, int)>();
    private BattlePlayer redPlayer;
    private BattlePlayer bluePlayer;

    public BattlePlayer RedPlayer => redPlayer ?? (redPlayer = CreateDefaultPlayer(ECampType.Red));

    public BattlePlayer BluePlayer => bluePlayer ?? (bluePlayer = CreateDefaultPlayer(ECampType.Blue));

    /// <summary>创建玩家时绑定完整武将名册。同一编号重建本局玩家时复用原有资产。</summary>
    internal PlayerHeroGrowth BindProfile(BattlePlayer player)
    {
        profilesByUid.TryGetValue(player.UId, out BattlePlayer previous);
        PlayerHeroGrowth growth = previous?.Growth ?? new PlayerHeroGrowth(player.UId);
        profilesByUid[player.UId] = player;
        return growth;
    }

    /// <summary>按唯一编号查找玩家资料，不要求玩家已进入本局。</summary>
    public BattlePlayer GetProfile(ulong playerUid)
    {
        profilesByUid.TryGetValue(playerUid, out BattlePlayer player);
        return player;
    }

    /// <summary>按玩家唯一编号和武将配置编号查询已有记录，查询不会生成玩家或武将。</summary>
    public HeroProgress GetHero(ulong playerUid, int heroCfgId)
    {
        BattlePlayer player = GetProfile(playerUid);
        return player != null && player.Heroes.TryGetValue(heroCfgId, out HeroProgress hero) ? hero : null;
    }

    /// <summary>仅消耗指定玩家的共享经验丹，提升该玩家的指定武将。</summary>
    public bool TryLevelUp(ulong playerUid, int heroCfgId)
    {
        return GetProfile(playerUid)?.Growth.TryLevelUp(heroCfgId) ?? false;
    }

    /// <summary>扣除指定玩家名下该武将的碎片，每次成功点亮一个星角。</summary>
    public bool TryStarUp(ulong playerUid, int heroCfgId)
    {
        return GetProfile(playerUid)?.Growth.TryStarUp(heroCfgId) ?? false;
    }

    /// <summary>按玩家和武将编号发放重复召唤奖励，独立于本局出场记录。</summary>
    public void AddHeroFragments(ulong playerUid, int heroCfgId, int amount)
    {
        GetProfile(playerUid)?.Growth.AddFragments(heroCfgId, amount);
    }

    /// <summary>同步玩家指定武将的累计星角数，正常升星走扣费接口。</summary>
    public void SetHeroCornerStar(ulong playerUid, int heroCfgId, int cornerStar)
    {
        GetHero(playerUid, heroCfgId)?.SetCornerStar(cornerStar);
    }

    /// <summary>检查本局是否已召唤，死亡和复活不释放本局名额。</summary>
    public bool HasSummonedHero(ulong playerUid, int heroCfgId)
    {
        return summonedHeroes.Contains((playerUid, heroCfgId));
    }

    /// <summary>只在战场创建武将成功后记录本局召唤。</summary>
    internal void RecordHeroSummon(ulong playerUid, int heroCfgId)
    {
        summonedHeroes.Add((playerUid, heroCfgId));
    }

    public BattlePlayer GetCampPlayer(ECampType campType)
    {
        return campType == ECampType.Red ? RedPlayer : BluePlayer;
    }

    /// <summary>查找已注册到本局的玩家。</summary>
    public BattlePlayer GetPlayer(ulong uid)
    {
        playerMap.TryGetValue(uid, out BattlePlayer player);
        return player;
    }

    /// <summary>按完整玩家编号创建本局玩家并加入阵营。</summary>
    public BattlePlayer CreatePlayerAndJoinCamp(ulong uid, string name, string avatarAddress, ECampType campType)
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

    /// <summary>注册本局玩家并更新养成界面的玩家资料。</summary>
    public void RegisterPlayer(BattlePlayer player)
    {
        profilesByUid[player.UId] = player;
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

    /// <summary>清理本局玩家、出场名额和礼物进度，保留所有玩家的养成数据。</summary>
    public void Reset()
    {
        foreach (BattlePlayer player in playerMap.Values)
        {
            player.ResetRankEntranceMovie();
            player.ResetCampEntered();
        }

        BattlePlayerGiftManager.Instance.Reset();

        summonedHeroes.Clear();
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

    /// <summary>创建默认阵营玩家并绑定完整武将资料。</summary>
    private BattlePlayer CreateDefaultPlayer(ECampType campType)
    {
        ulong uid = campType == ECampType.Red ? 30001UL : 30002UL;
        string name = campType == ECampType.Red ? "玩家A" : "玩家B";
        BattlePlayer player = new BattlePlayer(uid, name, string.Empty, 0, new BattleFormationInfo(campType));
        RegisterPlayer(player);
        return player;
    }
}
