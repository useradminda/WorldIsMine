using UnityEngine;
using UnityEngine.UI;
using TMPro;
/// <summary>显示并控制对局倒计时。</summary>
public class BattleTimerPanel : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI timerText;
    private float remainSeconds;

    /// <summary>开始指定秒数的倒计时。</summary>
    public void StartTimer(float seconds)
    {
        remainSeconds = Mathf.Max(0f, seconds);
        RefreshText();
    }

    /// <summary>暂停倒计时。</summary>
    public void PauseTimer()
    {
    }

    /// <summary>恢复倒计时。</summary>
    public void ResumeTimer()
    {
    }

    /// <summary>显示计时管理器提供的剩余秒数。</summary>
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
