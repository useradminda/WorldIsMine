using System;
using UnityEngine;

public sealed class BattleTimeManager : MonoBehaviour
{

    public static BattleTimeManager Instance { get; private set; }

    public event Action TimeReached;

    public float RemainingSeconds { get; private set; }

    public bool IsRunning { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void OnDestroy()
    {
        TimeReached = null;
        if (Instance == this) Instance = null;
    }

    public void Initialize(float durationSeconds)
    {
        RemainingSeconds = Mathf.Max(0f, durationSeconds);
        IsRunning = false;
        BattlePanel.Instance?.SetTimer(RemainingSeconds);
    }

    public void StartTimer()
    {
        if (RemainingSeconds <= 0f) { FinishTimer(); return; }
        IsRunning = true;
        BattlePanel.Instance?.SetTimer(RemainingSeconds);
    }

    public void PauseTimer() { IsRunning = false; }

    public void ResetTimer(float durationSeconds)
    {
        RemainingSeconds = Mathf.Max(0f, durationSeconds);
        IsRunning = false;
        BattlePanel.Instance?.SetTimer(RemainingSeconds);
    }

    public void ResumeTimer() { IsRunning = RemainingSeconds > 0f; }

    public void ManagerUpdate(float deltaTime)
    {
        if (!IsRunning) return;
        RemainingSeconds = Mathf.Max(0f, RemainingSeconds - Mathf.Max(0f, deltaTime));
        BattlePanel.Instance?.SetTimer(RemainingSeconds);
        if (RemainingSeconds <= 0f) FinishTimer();
    }

    private void FinishTimer()
    {
        if (!IsRunning && RemainingSeconds > 0f) return;
        RemainingSeconds = 0f;
        IsRunning = false;
        TimeReached?.Invoke();
    }
}
