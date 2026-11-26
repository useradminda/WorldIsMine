using System;
using UnityEngine;

/// <summary>战斗全局计时管理器，只在战斗开始后推进倒计时并通知胜负结算。</summary>
public sealed class BattleTimeManager : MonoBehaviour
{
    /// <summary>当前场景中的计时管理器实例。</summary>
    public static BattleTimeManager Instance { get; private set; }
    /// <summary>倒计时结束事件。</summary>
    public event Action TimeReached;
    /// <summary>当前剩余秒数。</summary>
    public float RemainingSeconds { get; private set; }
    /// <summary>当前是否正在计时。</summary>
    public bool IsRunning { get; private set; }

    /// <summary>初始化计时管理器单例。</summary>
    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    /// <summary>销毁时清理单例和事件。</summary>
    private void OnDestroy()
    {
        TimeReached = null;
        if (Instance == this) Instance = null;
    }

    /// <summary>设置战斗总时长并暂停计时。</summary>
    public void Initialize(float durationSeconds)
    {
        RemainingSeconds = Mathf.Max(0f, durationSeconds);
        IsRunning = false;
        BattlePanel.Instance?.SetTimer(RemainingSeconds);
    }

    /// <summary>开始战斗倒计时。</summary>
    public void StartTimer()
    {
        if (RemainingSeconds <= 0f) { FinishTimer(); return; }
        IsRunning = true;
        BattlePanel.Instance?.SetTimer(RemainingSeconds);
    }

    /// <summary>暂停战斗倒计时。</summary>
    public void PauseTimer() { IsRunning = false; }

    /// <summary>清理当前战斗计时并恢复到指定的初始时长。</summary>
    public void ResetTimer(float durationSeconds)
    {
        RemainingSeconds = Mathf.Max(0f, durationSeconds);
        IsRunning = false;
        BattlePanel.Instance?.SetTimer(RemainingSeconds);
    }

    /// <summary>恢复战斗倒计时。</summary>
    public void ResumeTimer() { IsRunning = RemainingSeconds > 0f; }

    /// <summary>推进计时并刷新 UI。</summary>
    public void ManagerUpdate(float deltaTime)
    {
        if (!IsRunning) return;
        RemainingSeconds = Mathf.Max(0f, RemainingSeconds - Mathf.Max(0f, deltaTime));
        BattlePanel.Instance?.SetTimer(RemainingSeconds);
        if (RemainingSeconds <= 0f) FinishTimer();
    }

    /// <summary>结束计时并通知战斗引擎。</summary>
    private void FinishTimer()
    {
        if (!IsRunning && RemainingSeconds > 0f) return;
        RemainingSeconds = 0f;
        IsRunning = false;
        TimeReached?.Invoke();
    }
}
