// 
public class BattleDefine
{
    public const int FootManWithCount = 20;
    public const float FootManHeightSegDis = 1.5f;
    public const float AreaTotalWith = 40f;
    public const float SpawnUnitPadding = 1f;
    /// <summary>普通非骑兵出生位置的横向分区数量。</summary>
    public const int InfantrySpawnSegmentCount = 3;
    /// <summary>每个出生分区的纵向排列数量。</summary>
    public const int InfantrySpawnVerticalCount = 5;

    public const int SearchInterval = 20;
}

// 阵营
public enum ECampType
{
    Red = 0,    // 红
    Blue = 1,   // 蓝
}

public enum EUnitType
{
    Solider,
    Wall
}
