public class BattleDefine
{
    /// <summary>只按配置判定武将，供养成和战斗共用，不要求已创建单位。</summary>
    public static bool IsHeroConfig(SoliderCfg cfg)
    {
        return cfg != null && cfg.unitType == 101;
    }

    public const int FootManWithCount = 20;
    public const float FootManHeightSegDis = 1.5f;
    public const float AreaTotalWith = 40f;
    public const float SpawnUnitPadding = 1f;

    public const int InfantrySpawnSegmentCount = 3;

    public const int InfantrySpawnVerticalCount = 5;

    public const float InfantrySpawnSegmentOffset = 12f;

    public const int SearchInterval = 20;

    private static long nextSoldierHudGroupId = 1;

    /// <summary>申请一组士兵血条的唯一编号。同一批送礼的当场士兵和排队补出的士兵共用。</summary>
    public static long AllocateSoldierHudGroupId()
    {
        return nextSoldierHudGroupId++;
    }

    /// <summary>新一局把士兵血条组编号从头开始计。</summary>
    public static void ResetSoldierHudGroupId()
    {
        nextSoldierHudGroupId = 1;
    }
}

public enum ECampType
{
    Red = 0,
    Blue = 1,
    // 仅结算通知使用。平局或重连后已无对局，不能把胜利分配给任意一方。
    NoWinner = -1,
}

public enum EUnitType
{
    Solider,
    Wall
}
