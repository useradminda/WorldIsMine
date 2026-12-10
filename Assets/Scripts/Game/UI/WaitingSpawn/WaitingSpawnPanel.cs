using UnityEngine;

public class WaitingSpawnPanel : BasePanel
{
    [SerializeField] private WaitingSpawnItem redItem;
    [SerializeField] private WaitingSpawnItem blueItem;
    [SerializeField] private bool refreshEveryFrame = true;

    private void Update()
    {
        if (refreshEveryFrame)
        {
            Refresh();
        }
    }

    public void Refresh()
    {
        UpdateItem(redItem, ECampType.Red);
        UpdateItem(blueItem, ECampType.Blue);
    }

    private void UpdateItem(WaitingSpawnItem item, ECampType campType)
    {
        if (item != null)
        {
            item.SetWaitingCount(UnitManager.Instance.GetWaitingUnitCount(campType));
        }
    }
}
