using UnityEngine;

public class UnitSpawnPanel : BasePanel
{
    [SerializeField] private UnitSpawnItem[] unitItems;

    public void SetUnitCount(int index, string unitName, Sprite icon, int count)
    {
        if (unitItems == null || index < 0 || index >= unitItems.Length || unitItems[index] == null)
        {
            return;
        }

        unitItems[index].SetData(unitName, icon, count);
    }
}
