public class BattleDefine
{
    public const int FootManWithCount = 20;
    public const float FootManHeightSegDis = 1.5f;
    public const float AreaTotalWith = 40f;
    public const float SpawnUnitPadding = 1f;

    public const int InfantrySpawnSegmentCount = 3;

    public const int InfantrySpawnVerticalCount = 5;

    public const float InfantrySpawnSegmentOffset = 12f;

    public const int SearchInterval = 20;
}

public enum ECampType
{
    Red = 0,
    Blue = 1,
}

public enum EUnitType
{
    Solider,
    Wall
}
