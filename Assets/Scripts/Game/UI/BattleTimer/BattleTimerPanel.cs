using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class BattleTimerPanel : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI timerText;
    private float remainSeconds;

    public void StartTimer(float seconds)
    {
        remainSeconds = Mathf.Max(0f, seconds);
        RefreshText();
    }

    public void PauseTimer()
    {
    }

    public void ResumeTimer()
    {
    }

    public void SetRemainSeconds(float seconds)
    {
        remainSeconds = Mathf.Max(0f, seconds);
        RefreshText();
    }

    private void RefreshText()
    {
        if (timerText != null)
        {
            int totalSeconds = Mathf.CeilToInt(remainSeconds);
            timerText.text = string.Format("{0:00}:{1:00}", totalSeconds / 60, totalSeconds % 60);
        }
    }
}
