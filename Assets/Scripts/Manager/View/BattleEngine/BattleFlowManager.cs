using System;
using System.Collections.Generic;
using UnityEngine;

public sealed class BattleFlowManager : MonoBehaviour
{

    public static BattleFlowManager Instance { get; private set; }

    public enum BattleFlowStepType
    {
        SendGift = 0,
    }

    /// <summary>
    /// 战场模拟流程的一步。用于按时间触发一次礼物，出兵、英雄和价值由礼物表决定。
    /// </summary>
    [Serializable]
    public sealed class BattleFlowStep
    {
        [Header("触发时间（秒）")]
        public float triggerTime = 15f;

        [Header("流程类型")]
        public BattleFlowStepType stepType = BattleFlowStepType.SendGift;

        [Header("礼物配置编号")]
        public int giftCfgId = 1;

        [Header("礼物数量")]
        public int giftCount = 1;
    }

    [Header("开启模拟流程")]
    [SerializeField] private bool enableFlow = true;

    [SerializeField] private List<BattleFlowStep> steps = new List<BattleFlowStep>();

    private readonly List<BattleFlowStep> orderedSteps = new List<BattleFlowStep>();
    private float elapsed;
    private int nextStepIndex;
    private bool flowRunning;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(this);
            return;
        }

        Instance = this;
        EnsureDefaultSteps();
    }

    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    private void Update()
    {
        if (!enableFlow)
        {
            return;
        }

        BattleEngine engine = BattleEngine.Instance;
        bool battleRunning = engine.IsBattleStarted && !engine.IsBattleFinished;
        if (!battleRunning)
        {
            flowRunning = false;
            return;
        }

        if (!flowRunning)
        {
            BeginFlow();
        }

        elapsed += Time.deltaTime;
        PlayDueSteps();
    }

    public void SetFlowEnabled(bool enabled)
    {
        enableFlow = enabled;
        if (!enableFlow)
        {
            flowRunning = false;
        }
    }

    public void RestartFlow()
    {
        flowRunning = false;
    }

    private void EnsureDefaultSteps()
    {
        if (steps.Count > 0)
        {
            return;
        }

        steps.Add(CreateGiftStep(15f, 1, 1));
        steps.Add(CreateGiftStep(30f, 2, 1));
    }

    /// <summary>
    /// 创建一步送礼流程，只记录触发时间、礼物编号和礼物数量。
    /// </summary>
    private static BattleFlowStep CreateGiftStep(float triggerTime, int giftCfgId, int giftCount)
    {
        return new BattleFlowStep
        {
            triggerTime = triggerTime,
            stepType = BattleFlowStepType.SendGift,
            giftCfgId = giftCfgId,
            giftCount = giftCount,
        };
    }

    private void BeginFlow()
    {
        elapsed = 0f;
        nextStepIndex = 0;
        flowRunning = true;
        PrepareCampPlayer(ECampType.Red, "玩家A");
        PrepareCampPlayer(ECampType.Blue, "玩家B");
        orderedSteps.Clear();
        for (int i = 0; i < steps.Count; i++)
        {
            if (steps[i] != null)
            {
                orderedSteps.Add(steps[i]);
            }
        }

        orderedSteps.Sort(CompareStepTime);
    }

    private void PrepareCampPlayer(ECampType campType, string playerName)
    {
        BattlePlayer player = BattlePlayerManager.Instance.GetCampPlayer(campType);
        player.ResetBattleStats();
        BattlePlayerManager.Instance.CreatePlayerAndJoinCamp(player.UId, playerName, player.AvatarAddress, campType);
    }

    private static int CompareStepTime(BattleFlowStep left, BattleFlowStep right)
    {
        return left.triggerTime.CompareTo(right.triggerTime);
    }

    private void PlayDueSteps()
    {
        while (nextStepIndex < orderedSteps.Count && elapsed >= orderedSteps[nextStepIndex].triggerTime)
        {
            PlayStep(orderedSteps[nextStepIndex]);
            nextStepIndex++;
            if (BattleEngine.Instance.IsBattleFinished)
            {
                flowRunning = false;
                return;
            }
        }
    }

    private void PlayStep(BattleFlowStep step)
    {
        PlayGift(ECampType.Red, step);
        PlayGift(ECampType.Blue, step);
    }

    /// <summary>
    /// 按流程步骤给指定阵营送出礼物。出兵、英雄和价值由礼物表处理。
    /// </summary>
    private void PlayGift(ECampType campType, BattleFlowStep step)
    {
        int giftCount = step.giftCount > 0 ? step.giftCount : 1;
        BattleChatSendGiftPanel.Instance?.SimulateSendGift(step.giftCfgId, campType, giftCount);
    }
}
