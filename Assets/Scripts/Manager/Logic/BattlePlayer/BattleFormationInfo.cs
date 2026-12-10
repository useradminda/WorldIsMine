public sealed class BattleFormationInfo
{

    public ECampType CampType { get; private set; }

    public bool IsLeftSide => CampType == ECampType.Red;

    public bool IsRightSide => CampType == ECampType.Blue;

    public BattleFormationInfo(ECampType campType)
    {
        CampType = campType;
    }

    public void SetCampType(ECampType campType)
    {
        CampType = campType;
    }
}
