using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// 模拟一场约一分钟的战斗流程。
/// 挂在战斗场景的 BattleEngine 上，可开关。按配置的时间点让红蓝双方送礼、记录充值，并召唤士兵和英雄。胜点按每场胜负结算，不在送礼时发放。胜负由城池血量被打掉后的现有战斗流程结算。
/// </summary>
public sealed class BattleFlowManager : MonoBehaviour
{
    /// <summary>当前场景中的模拟战斗流程。</summary>
    public static BattleFlowManager Instance { get; private set; }

    /// <summary>流程步骤类型。送礼负责记录充值，并出兵出英雄。</summary>
    public enum BattleFlowStepType
    {
        SendGift = 0,
    }

    /// <summary>
    /// 一个可在预制体上配置的战斗时间点。
    /// 礼物和兵种英雄的对应表尚未接入，召唤哪支兵、哪名英雄先直接配在这一步上。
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

        [Header("充值价值")]
        public int rechargeValue = 100;

        [Header("红方士兵配置")]
        public int redSoldierCfgId = 101;

        [Header("蓝方士兵配置")]
        public int blueSoldierCfgId = 201;

        [Header("士兵数量")]
        public int soldierCount = 10;

        [Header("红方英雄配置")]
        public int redHeroCfgId = 1001;

        [Header("蓝方英雄配置")]
        public int blueHeroCfgId = 2001;

        [Header("英雄数量")]
        public int heroCount = 1;
    }

    [Header("开启模拟流程")]
    [SerializeField] private bool enableFlow = true;

    [SerializeField] private List<BattleFlowStep> steps = new List<BattleFlowStep>();

    private readonly List<BattleFlowStep> orderedSteps = new List<BattleFlowStep>();
    private float elapsed;
    private int nextStepIndex;
    private bool flowRunning;

    /// <summary>注册场景单例，并在没有配置时填入一场约一分钟的默认流程。</summary>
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

    /// <summary>销毁时清理场景单例。</summary>
    private void OnDestroy()
    {
        if (Instance == this)
        {
            Instance = null;
        }
    }

    /// <summary>战斗进行中推进流程时间，到点后执行尚未播放的步骤。</summary>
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

    /// <summary>开启或关闭模拟流程。关闭后不再推进时间点，已经发生的战斗保留。</summary>
    public void SetFlowEnabled(bool enabled)
    {
        enableFlow = enabled;
        if (!enableFlow)
        {
            flowRunning = false;
        }
    }

    /// <summary>从零重新开始当前配置的流程，下一帧战斗仍在进行时会重新计时。</summary>
    public void RestartFlow()
    {
        flowRunning = false;
    }

    /// <summary>没有配置步骤时，写入 15 秒礼物 1、30 秒礼物 2。</summary>
    private void EnsureDefaultSteps()
    {
        if (steps.Count > 0)
        {
            return;
        }

        steps.Add(CreateGiftStep(15f, 1, 100, 101, 201, 1001, 2001));
        steps.Add(CreateGiftStep(30f, 2, 200, 102, 202, 1002, 2002));
    }

    /// <summary>创建一条双方送礼、出兵、出英雄的默认步骤。</summary>
    private static BattleFlowStep CreateGiftStep(
        float triggerTime,
        int giftCfgId,
        int rechargeValue,
        int redSoldierCfgId,
        int blueSoldierCfgId,
        int redHeroCfgId,
        int blueHeroCfgId)
    {
        return new BattleFlowStep
        {
            triggerTime = triggerTime,
            stepType = BattleFlowStepType.SendGift,
            giftCfgId = giftCfgId,
            giftCount = 1,
            rechargeValue = rechargeValue,
            redSoldierCfgId = redSoldierCfgId,
            blueSoldierCfgId = blueSoldierCfgId,
            soldierCount = 10,
            redHeroCfgId = redHeroCfgId,
            blueHeroCfgId = blueHeroCfgId,
            heroCount = 1,
        };
    }

    /// <summary>清零流程计时，让红蓝默认玩家入场，并按时间点排序步骤。</summary>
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

    /// <summary>重置阵营默认玩家本场数据，并触发一次入场提示。</summary>
    private void PrepareCampPlayer(ECampType campType, string playerName)
    {
        BattlePlayer player = BattlePlayerManager.Instance.GetCampPlayer(campType);
        player.ResetBattleStats();
        BattlePlayerManager.Instance.CreatePlayerAndJoinCamp(player.UId, playerName, player.AvatarAddress, campType);
    }

    /// <summary>按触发时间从早到晚排列流程步骤。</summary>
    private static int CompareStepTime(BattleFlowStep left, BattleFlowStep right)
    {
        return left.triggerTime.CompareTo(right.triggerTime);
    }

    /// <summary>执行所有已经到达触发时间的步骤。</summary>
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

    /// <summary>执行一条双方送礼步骤。</summary>
    private void PlayStep(BattleFlowStep step)
    {
        PlayGift(ECampType.Red, step);
        PlayGift(ECampType.Blue, step);
    }

    /// <summary>让一个阵营完成一次送礼、充值入账，并召唤配置的士兵和英雄。</summary>
    private void PlayGift(ECampType campType, BattleFlowStep step)
    {
        BattlePlayer player = BattlePlayerManager.Instance.GetCampPlayer(campType);
        int giftCount = step.giftCount > 0 ? step.giftCount : 1;
        if (step.rechargeValue > 0)
        {
            BattlePlayerManager.Instance.RecordRecharge(player, step.rechargeValue);
            player.AddGiftValue(step.rechargeValue);
        }

        BattleChatSendGiftPanel.Instance?.SimulateSendGift(step.giftCfgId, campType, giftCount);
        int soldierCfgId = campType == ECampType.Red ? step.redSoldierCfgId : step.blueSoldierCfgId;
        int heroCfgId = campType == ECampType.Red ? step.redHeroCfgId : step.blueHeroCfgId;
        SpawnUnits(campType, player, soldierCfgId, step.soldierCount, false);
        SpawnUnits(campType, player, heroCfgId, step.heroCount, true);
    }

    /// <summary>按配置召唤一组士兵或英雄，并补上召唤提示、视频和头顶信息。</summary>
    private void SpawnUnits(ECampType campType, BattlePlayer player, int cfgId, int count, bool isHero)
    {
        if (cfgId <= 0 || count <= 0 || BattleEngine.Instance.IsBattleFinished)
        {
            return;
        }

        List<UnitLogicBase> createdUnits = BattleEngine.Instance.CreateUnit(cfgId, campType, count, player);
        SoliderCfg soldierCfg = SoliderCfgConfig.Ins.SearchById(cfgId);
        string iconPath = soldierCfg != null ? soldierCfg.headImg : string.Empty;
        if (isHero)
        {
            BattlePanel.Instance?.EnqueueHeroCall(campType, cfgId, player);
            CreateHeroHud(createdUnits);
        }
        else
        {
            BattlePanel.Instance?.EnqueueSoldierCall(campType, cfgId, count, player, iconPath);
            CreateSoldierHud(createdUnits, player);
        }

        PlayUnitMovie(soldierCfg, player);
    }

    /// <summary>为本次实际创建出来的英雄补头顶信息。</summary>
    private void CreateHeroHud(List<UnitLogicBase> createdUnits)
    {
        if (BattleHUDPanel.Instance == null)
        {
            return;
        }

        for (int i = 0; i < createdUnits.Count; i++)
        {
            UnitLogicBase heroLogic = createdUnits[i];
            if (heroLogic == null || heroLogic.IsDead)
            {
                continue;
            }

            BattleHUDPanel.Instance.CreateHeroHud(heroLogic);
        }
    }

    /// <summary>为本次实际创建出来的士兵刷新整组头顶信息。</summary>
    private void CreateSoldierHud(List<UnitLogicBase> createdUnits, BattlePlayer player)
    {
        if (BattleHUDPanel.Instance == null || createdUnits.Count == 0)
        {
            return;
        }

        List<UnitLogicBase> aliveUnits = new List<UnitLogicBase>();
        for (int i = 0; i < createdUnits.Count; i++)
        {
            UnitLogicBase soldierLogic = createdUnits[i];
            if (soldierLogic != null && !soldierLogic.IsDead)
            {
                aliveUnits.Add(soldierLogic);
            }
        }

        if (aliveUnits.Count > 0)
        {
            BattleHUDPanel.Instance.CreateSoldierGroupHud(aliveUnits, player);
        }
    }

    /// <summary>有召唤视频时，把视频加入播放队列。</summary>
    private void PlayUnitMovie(SoliderCfg soldierCfg, BattlePlayer player)
    {
        if (soldierCfg == null || string.IsNullOrEmpty(soldierCfg.moviePath) || BattleMoviePanel.Instance == null)
        {
            return;
        }

        string eventName = string.IsNullOrEmpty(soldierCfg.des) ? soldierCfg.name : soldierCfg.des;
        BattleMoviePanel.Instance.EnqueueSoldier(soldierCfg.moviePath, eventName, player);
    }
}
