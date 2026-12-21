using UnityEngine;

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

    public static BattlePanel Instance { get; private set; }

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

    public void StopCityHpShake()
    {
        cityHpPanel?.StopDamageShake();
    }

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

    public void RefreshCityHp()
    {
        UnitLogicBase redWall = UnitManager.Instance.GetWallLogic(ECampType.Red);
        UnitLogicBase blueWall = UnitManager.Instance.GetWallLogic(ECampType.Blue);
        if (redWall != null && blueWall != null)
        {
            SetCityHp(redWall.Prop.Hp, redWall.Prop.MaxHp, blueWall.Prop.Hp, blueWall.Prop.MaxHp);
        }
    }

    private void OnDestroy()
    {
        BattleScoreManager.Instance.Changed -= OnScoreChanged;
        if (Instance == this) Instance = null;
    }

    private void OnScoreChanged(int totalScore, int victoryPoint)
    {
        SetScore(totalScore);
    }

    public void SetScore(int totalScore)
    {
        if (scorePanel != null)
        {
            scorePanel.SetScore(totalScore);
        }
    }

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

    public void PauseTimer()
    {
        BattleTimeManager.Instance?.PauseTimer();
        if (timerPanel != null) timerPanel.PauseTimer();
    }

    public void ResumeTimer()
    {
        BattleTimeManager.Instance?.ResumeTimer();
        if (timerPanel != null) timerPanel.ResumeTimer();
    }

    public void SetTimer(float seconds)
    {
        if (timerPanel != null) timerPanel.SetRemainSeconds(seconds);
    }

    public void SetCityHp(float redCurrent, float redMax, float blueCurrent, float blueMax)
    {
        if (cityHpPanel != null) cityHpPanel.SetCityHp(redCurrent, redMax, blueCurrent, blueMax);
    }

    public void SetWaitingSoldierCount(int redCount, int blueCount)
    {
        if (soldierQueuePanel != null) soldierQueuePanel.SetWaitingSoldierCount(redCount, blueCount);
    }

    public void RefreshWaitingSoldierCount()
    {
        SetWaitingSoldierCount(
            UnitManager.Instance.GetWaitingSoldierCount(ECampType.Red),
            UnitManager.Instance.GetWaitingSoldierCount(ECampType.Blue));
    }

    public void EnqueueHeroCall(ECampType campType, int heroCfgId, BattlePlayer player)
    {
        if (heroInfoPanel != null)
        {
            heroInfoPanel.EnqueueHero(campType, heroCfgId, player);
        }
    }

    public void EnqueueHeroSkill(ECampType campType, int heroCfgId, BattlePlayer player, string skillName, Sprite heroIcon = null)
    {
        if (heroOperateSkillPanel != null)
        {
            heroOperateSkillPanel.EnqueueSkill(campType, heroCfgId, player, skillName, heroIcon);
        }
    }

    public void EnqueueSoldierCall(ECampType campType, int soldierCfgId, int count, BattlePlayer player, string iconPath)
    {
        if (soldierCallPanel != null)
        {
            soldierCallPanel.EnqueueSoldier(campType, soldierCfgId, count, player, iconPath);
        }
    }

    public void EnqueueHeroLive(ECampType campType, int heroCfgId, BattlePlayer player, bool isRevive, float reviveSeconds)
    {
        if (heroLivePanel != null)
        {
            heroLivePanel.EnqueueHeroLive(campType, heroCfgId, player, isRevive, reviveSeconds);
        }
    }

    public void RefreshPlayerGiftSort()
    {
        if (playerGiftSortPanel != null)
        {
            playerGiftSortPanel.Refresh();
        }
    }

    public void EnqueuePlayerSendGift(ECampType campType, BattlePlayer player, int giftCfgId, int giftCount)
    {
        if (playerSendGiftPanel != null)
        {
            playerSendGiftPanel.EnqueueGift(campType, player, giftCfgId, giftCount);
        }
    }

    public void EnqueuePlayerEnter(ECampType campType, BattlePlayer player)
    {
        if (playerEnterPanel != null)
        {
            playerEnterPanel.EnqueuePlayerEnter(campType, player);
        }
    }

    /// <summary>百杀提示读取玩家的最新武将等级，不依赖战斗单位保存养成信息。</summary>
    public void EnqueueHeroLevelUp(ECampType campType, int heroCfgId, BattlePlayer player, int killCount)
    {
        if (skillUpLvlPanel != null)
        {
            int level = BattlePlayerManager.Instance.GetHero(player.UId, heroCfgId)?.Level ?? 1;
            skillUpLvlPanel.EnqueueLevelUp(campType, heroCfgId, player, level, killCount);
        }
    }
}
