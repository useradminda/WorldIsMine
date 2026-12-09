using UnityEngine;

/// <summary>战斗面板的 UI 聚合入口。</summary>
public class BattlePanel : BasePanel
{
    [SerializeField] private BattleScorePanel scorePanel;
    [SerializeField] private BattleTimerPanel timerPanel;
    [SerializeField] private BattleCityHpPanel cityHpPanel;
    [SerializeField] private BattleSoldierQueuePanel soldierQueuePanel;
    [SerializeField] private BattleHeroCallInfoPanel heroInfoPanel;
    [SerializeField] private BattleHeroOperateSkillPanel heroOperateSkillPanel;
    [SerializeField] private BattleSoldierCallPanel soldierCallPanel;
    [SerializeField] private BattleHeroLivePanel heroLivePanel;
    [SerializeField] private SkillUpLvlPanel skillUpLvlPanel;
    [SerializeField] private BattlePlayerEnterPanel playerEnterPanel;
    [SerializeField] private BattlePlayerGiftSortPanel playerGiftSortPanel;
    [SerializeField] private BattlePlayerSendGiftPanel playerSendGiftPanel;

    /// <summary>当前战斗 UI 面板实例。</summary>
    public static BattlePanel Instance { get; private set; }

    /// <summary>清理战斗提示队列和正在播放的展示。</summary>
    public void ClearBattle()
    {
        heroInfoPanel?.ClearBattle();
        heroOperateSkillPanel?.ClearBattle();
        soldierCallPanel?.ClearBattle();
        heroLivePanel?.ClearBattle();
        skillUpLvlPanel?.ClearAll();
        playerEnterPanel?.ClearBattle();
        playerGiftSortPanel?.ClearBattle();
        playerSendGiftPanel?.ClearBattle();
        cityHpPanel?.ClearBattle();
        BattleMoviePanel.Instance?.Close();
    }

    /// <summary>停止城门血条抖动，保留当前血量数字。</summary>
    public void StopCityHpShake()
    {
        cityHpPanel?.StopDamageShake();
    }

    /// <summary>注册战斗 UI 面板并订阅全局 UI 数据变化。</summary>
    private void Awake()
    {
        Instance = this;
        if (heroLivePanel == null)
        {
            Debug.LogError("BattlePanel 未挂载 BattleHeroLivePanel，请在 Inspector 中绑定英雄死亡/重生子面板。", this);
        }
        BattleScoreManager.Instance.Changed += OnScoreChanged;
        SetScore(BattleScoreManager.Instance.TotalScore);
        RefreshCityHp();
        RefreshWaitingSoldierCount();
    }

    /// <summary>从红蓝城门逻辑读取血量并刷新城门血量子面板。</summary>
    public void RefreshCityHp()
    {
        UnitLogicBase redWall = UnitManager.Instance.GetWallLogic(ECampType.Red);
        UnitLogicBase blueWall = UnitManager.Instance.GetWallLogic(ECampType.Blue);
        if (redWall != null && blueWall != null)
        {
            SetCityHp(redWall.Prop.Hp, redWall.Prop.MaxHp, blueWall.Prop.Hp, blueWall.Prop.MaxHp);
        }
    }

    /// <summary>解除全局 UI 数据事件并清理面板实例。</summary>
    private void OnDestroy()
    {
        BattleScoreManager.Instance.Changed -= OnScoreChanged;
        if (Instance == this) Instance = null;
    }

    /// <summary>响应积分池变化并转发给积分子面板。</summary>
    private void OnScoreChanged(int totalScore, int victoryPoint)
    {
        SetScore(totalScore);
    }
    /// <summary>设置全局积分池总数。</summary>
    public void SetScore(int totalScore)
    {
        if (scorePanel != null)
        {
            scorePanel.SetScore(totalScore);
        }
    }

    /// <summary>开始战斗倒计时。</summary>
    public void StartTimer(float seconds)
    {
        if (BattleTimeManager.Instance != null)
        {
            BattleTimeManager.Instance.Initialize(seconds);
            BattleTimeManager.Instance.StartTimer();
            return;
        }
        if (timerPanel != null) timerPanel.StartTimer(seconds);
    }

    /// <summary>暂停战斗倒计时。</summary>
    public void PauseTimer()
    {
        BattleTimeManager.Instance?.PauseTimer();
        if (timerPanel != null) timerPanel.PauseTimer();
    }

    /// <summary>恢复战斗倒计时。</summary>
    public void ResumeTimer()
    {
        BattleTimeManager.Instance?.ResumeTimer();
        if (timerPanel != null) timerPanel.ResumeTimer();
    }

    /// <summary>显示全局计时管理器提供的剩余时间。</summary>
    public void SetTimer(float seconds)
    {
        if (timerPanel != null) timerPanel.SetRemainSeconds(seconds);
    }

    /// <summary>设置红蓝双方城池血量。</summary>
    public void SetCityHp(float redCurrent, float redMax, float blueCurrent, float blueMax)
    {
        if (cityHpPanel != null) cityHpPanel.SetCityHp(redCurrent, redMax, blueCurrent, blueMax);
    }

    /// <summary>设置红蓝双方等待队列士兵数量。</summary>
    public void SetWaitingSoldierCount(int redCount, int blueCount)
    {
        if (soldierQueuePanel != null) soldierQueuePanel.SetWaitingSoldierCount(redCount, blueCount);
    }

    /// <summary>从单位管理器读取红蓝等待士兵数量并刷新子面板。</summary>
    public void RefreshWaitingSoldierCount()
    {
        SetWaitingSoldierCount(
            UnitManager.Instance.GetWaitingSoldierCount(ECampType.Red),
            UnitManager.Instance.GetWaitingSoldierCount(ECampType.Blue));
    }

    /// <summary>将一次英雄召唤提示加入对应阵营的队列。</summary>
    public void EnqueueHeroCall(ECampType campType, int heroCfgId, BattlePlayer player)
    {
        if (heroInfoPanel != null)
        {
            heroInfoPanel.EnqueueHero(campType, heroCfgId, player);
        }
    }

    /// <summary>将一次英雄技能释放提示加入对应阵营的队列。</summary>
    public void EnqueueHeroSkill(ECampType campType, int heroCfgId, BattlePlayer player, string skillName, Sprite heroIcon = null)
    {
        if (heroOperateSkillPanel != null)
        {
            heroOperateSkillPanel.EnqueueSkill(campType, heroCfgId, player, skillName, heroIcon);
        }
    }

    /// <summary>将一次玩家使用物品召唤士兵的提示加入对应阵营队列。</summary>
    public void EnqueueSoldierCall(ECampType campType, int soldierCfgId, int count, BattlePlayer player, string iconPath)
    {
        if (soldierCallPanel != null)
        {
            soldierCallPanel.EnqueueSoldier(campType, soldierCfgId, count, player, iconPath);
        }
    }

    /// <summary>将英雄死亡或重生事件转发给英雄生存状态子面板。</summary>
    public void EnqueueHeroLive(ECampType campType, int heroCfgId, BattlePlayer player, bool isRevive, float reviveSeconds)
    {
        if (heroLivePanel != null)
        {
            heroLivePanel.EnqueueHeroLive(campType, heroCfgId, player, isRevive, reviveSeconds);
        }
    }

    /// <summary>按最新充值和榜单名次重绘本场玩家送礼排行。</summary>
    public void RefreshPlayerGiftSort()
    {
        if (playerGiftSortPanel != null)
        {
            playerGiftSortPanel.Refresh();
        }
    }

    /// <summary>将一次玩家送礼详情加入对应阵营的队列。</summary>
    public void EnqueuePlayerSendGift(ECampType campType, BattlePlayer player, int giftCfgId, int giftCount)
    {
        if (playerSendGiftPanel != null)
        {
            playerSendGiftPanel.EnqueueGift(campType, player, giftCfgId, giftCount);
        }
    }

    /// <summary>将一次玩家加入阵营的提示加入对应阵营的队列。</summary>
    public void EnqueuePlayerEnter(ECampType campType, BattlePlayer player)
    {
        if (playerEnterPanel != null)
        {
            playerEnterPanel.EnqueuePlayerEnter(campType, player);
        }
    }

    /// <summary>将一次英雄升级提示加入对应阵营的队列。</summary>
    public void EnqueueHeroLevelUp(ECampType campType, int heroCfgId, BattlePlayer player, int level, int killCount)
    {
        if (skillUpLvlPanel != null)
        {
            skillUpLvlPanel.EnqueueLevelUp(campType, heroCfgId, player, level, killCount);
        }
    }
}
