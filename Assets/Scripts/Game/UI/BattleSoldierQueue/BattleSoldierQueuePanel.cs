using UnityEngine;
using TMPro;

public class BattleSoldierQueuePanel : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI redWaitingSoldierText;
    [SerializeField] private TextMeshProUGUI blueWaitingSoldierText;

    public void SetWaitingSoldierCount(int redCount, int blueCount)
    {
        SetRedWaitingSoldierCount(redCount);
        SetBlueWaitingSoldierCount(blueCount);
    }

    public void SetRedWaitingSoldierCount(int count)
    {
        SetText(redWaitingSoldierText, count);
    }

    public void SetBlueWaitingSoldierCount(int count)
    {
        SetText(blueWaitingSoldierText, count);
    }

    private void SetText(TextMeshProUGUI target, int value)
    {
        if (target != null) target.text = Mathf.Max(0, value).ToString();
    }
}
