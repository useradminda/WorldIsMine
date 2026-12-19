using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 战场模拟流程。按时间触发玩家加入阵营，以及已加入玩家送礼。
/// </summary>
public sealed class BattleFlowManager : MonoBehaviour
{
    public static BattleFlowManager Instance { get; private set; }

    public enum BattleFlowStepType
    {
        SendGift = 0,
        JoinCamp = 1,
    }

    /// <summary>
    /// 战场模拟流程的一步。可按时间让玩家加入阵营，或让已加入该阵营的玩家送礼。
    /// </summary>
    [Serializable]
    public sealed class BattleFlowStep
    {
        [Header("触发时间（秒）")]
        public float triggerTime = 15f;

        [Header("流程类型")]
        public BattleFlowStepType stepType = BattleFlowStepType.SendGift;

        [Header("阵营")]
        public ECampType campType = ECampType.Red;

        [Header("玩家名称")]
        public string playerName = string.Empty;

        [Header("玩家排行")]
        public int playerRank;

        [Header("礼物配置编号")]
        public int giftCfgId = 1;

        [Header("礼物数量")]
        public int giftCount = 1;
    }

    [Header("开启模拟流程")]
    [SerializeField] private bool enableFlow = true;

    [SerializeField] private List<BattleFlowStep> steps = new List<BattleFlowStep>();

    private readonly List<BattleFlowStep> orderedSteps = new List<BattleFlowStep>();
    private int nextFlowPlayerUid = 40001;
    private float elapsed;
    private int nextStepIndex;
    private bool flowRunning;

    /// <summary>注册流程单例，并在没有配置时放入默认送礼步骤。</summary>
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

    /// <summary>销毁时清理单例。</summary>
    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>战斗进行中按时间推进流程。</summary>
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

    /// <summary>开关模拟流程。</summary>
    public void SetFlowEnabled(bool enabled)
    {
        enableFlow = enabled;
        if (!enableFlow)
        {
            flowRunning = false;
        }
    }

    /// <summary>下次进入战斗时重新从头播放流程。</summary>
    public void RestartFlow()
    {
        flowRunning = false;
    }

    /// <summary>没有手工步骤时，给红蓝各放一步默认送礼。</summary>
    private void EnsureDefaultSteps()
    {
        if (steps.Count > 0)
        {
            return;
        }

        steps.Add(CreateGiftStep(15f, ECampType.Red, 1, 1));
        steps.Add(CreateGiftStep(30f, ECampType.Blue, 2, 1));
    }

    /// <summary>创建一步送礼流程，记录触发时间、阵营、礼物编号和数量。</summary>
    private static BattleFlowStep CreateGiftStep(float triggerTime, ECampType campType, int giftCfgId, int giftCount)
    {
        return new BattleFlowStep
        {
            triggerTime = triggerTime,
            stepType = BattleFlowStepType.SendGift,
            campType = campType,
            giftCfgId = giftCfgId,
            giftCount = giftCount,
        };
    }

    /// <summary>开始一轮流程，并按触发时间排序。</summary>
    private void BeginFlow()
    {
        elapsed = 0f;
        nextStepIndex = 0;
        nextFlowPlayerUid = 40001;
        flowRunning = true;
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

    /// <summary>按触发时间从早到晚排序。</summary>
    private static int CompareStepTime(BattleFlowStep left, BattleFlowStep right)
    {
        return left.triggerTime.CompareTo(right.triggerTime);
    }

    /// <summary>播放已经到达触发时间的步骤。</summary>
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

    /// <summary>按步骤类型触发加入阵营或送礼。</summary>
    private void PlayStep(BattleFlowStep step)
    {
        if (step.stepType == BattleFlowStepType.JoinCamp)
        {
            PlayJoinCamp(step);
            return;
        }

        PlayGift(step);
    }

    /// <summary>模拟红方评论 1、蓝方评论 2，再按配置创建玩家并加入对应阵营。</summary>
    private void PlayJoinCamp(BattleFlowStep step)
    {
        string comment = step.campType == ECampType.Red ? "1" : "2";
        BattleChatSendGiftPanel.Instance?.ShowComment(step.playerName, comment);

        int uid = nextFlowPlayerUid;
        nextFlowPlayerUid++;
        BattlePlayer player = new BattlePlayer(uid, step.playerName, string.Empty, 0, new BattleFormationInfo(step.campType));
        player.SetRank(step.playerRank);
        BattlePlayerManager.Instance.RegisterPlayer(player);
        BattlePlayerManager.Instance.CreatePlayerAndJoinCamp(uid, step.playerName, string.Empty, step.campType);
    }

    /// <summary>让指定阵营里已经加入的玩家各自送出这份礼物。</summary>
    private void PlayGift(BattleFlowStep step)
    {
        int giftCount = step.giftCount > 0 ? step.giftCount : 1;
        List<BattlePlayer> players = CollectJoinedPlayers(step.campType);
        for (int i = 0; i < players.Count; i++)
        {
            BattleChatSendGiftPanel.Instance?.SimulateSendGift(players[i], step.campType, step.giftCfgId, giftCount);
        }
    }

    /// <summary>收集本场已经加入指定阵营的玩家。</summary>
    private List<BattlePlayer> CollectJoinedPlayers(ECampType campType)
    {
        List<BattlePlayer> result = new List<BattlePlayer>();
        List<BattlePlayer> players = BattlePlayerManager.Instance.GetAllPlayers();
        for (int i = 0; i < players.Count; i++)
        {
            BattlePlayer player = players[i];
            if (player.HasEnteredCamp && player.FormationInfo != null && player.FormationInfo.CampType == campType)
            {
                result.Add(player);
            }
        }

        return result;
    }
}
