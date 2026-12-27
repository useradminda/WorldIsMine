using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>按玩家和武将编号展示常驻属性、处理养成，不读取战场状态。</summary>
public class HeroInfoPanel : MonoBehaviour
{
    // 单位表中蜀国武将使用第 3 层，魏国武将使用第 4 层，与玩家当前是否参战无关。
    private const int WeiHeroLayer = 4;

    [SerializeField] private PlayerInfoPanel playerInfoPanel;
    [SerializeField] private Button previousHeroButton;
    [SerializeField] private Button nextHeroButton;
    [SerializeField] private HeroStarRewards starRewards;
    [SerializeField] private HeroPortraitMotion portraitMotion;
    [SerializeField] private TextMeshProUGUI heroNameText;
    [SerializeField] private Image heroNameBrush;
    [SerializeField] private Sprite redNameBrush;
    [SerializeField] private Sprite blueNameBrush;
    [SerializeField] private TextMeshProUGUI hpText;
    [SerializeField] private Image hpFill;
    [SerializeField] private Sprite redHpFill;
    [SerializeField] private Sprite blueHpFill;
    [SerializeField] private TextMeshProUGUI attackText;
    [SerializeField] private TextMeshProUGUI moveSpeedText;
    [SerializeField] private TextMeshProUGUI attackDistanceText;
    [SerializeField] private TextMeshProUGUI experienceText;
    [SerializeField] private TextMeshProUGUI levelText;
    [SerializeField] private Image[] starImages;
    [SerializeField] private Sprite[] starSteps;
    [SerializeField] private TextMeshProUGUI fragmentText;
    [SerializeField] private Button upgradeButton;
    [SerializeField] private Button starUpButton;

    private BattlePlayer owner;
    private HeroProgress progress;
    private readonly List<int> heroIds = new List<int>();
    private int displayedLevel, displayedCornerStar, displayedExperience, displayedFragments;

    /// <summary>绑定养成操作。选定有效武将前禁止扣费。</summary>
    private void Awake()
    {
        upgradeButton.onClick.AddListener(Upgrade);
        starUpButton.onClick.AddListener(StarUp);
        previousHeroButton.onClick.AddListener(() => SwitchHero(-1));
        nextHeroButton.onClick.AddListener(() => SwitchHero(1));
        if (progress == null) upgradeButton.interactable = starUpButton.interactable = false;
    }

    /// <summary>按玩家和武将编号打开养成信息，无需创建战斗单位或加入阵营。</summary>
    public bool SetHeroInfo(BattlePlayer player, int heroCfgId)
    {
        if (owner != player)
        {
            owner = player;
            heroIds.Clear();
            if (player != null) heroIds.AddRange(player.Heroes.Keys);
            heroIds.Sort();
        }
        previousHeroButton.interactable = nextHeroButton.interactable = heroIds.Count > 1;
        progress = player == null ? null : BattlePlayerManager.Instance.GetHero(player.UId, heroCfgId);
        if (progress == null)
        {
            upgradeButton.interactable = starUpButton.interactable = false;
            return false;
        }

        playerInfoPanel.SetPlayerInfo(owner);
        portraitMotion.Show(progress.Config, false);
        RefreshHeroIdentity(progress.Config);
        RefreshAttackDistance();
        starRewards.Bind(progress);
        RefreshGrowth();
        return true;
    }

    /// <summary>按武将编号在当前玩家的完整名册中循环切换，未出战的武将也可养成。</summary>
    private void SwitchHero(int step)
    {
        if (progress == null || heroIds.Count < 2) return;
        int index = heroIds.IndexOf(progress.HeroCfgId);
        SetHeroInfo(owner, heroIds[(index + step + heroIds.Count) % heroIds.Count]);
    }

    /// <summary>按武将配置切换阵营笔刷和血条，去掉兵种备注后逐字竖排姓名。</summary>
    private void RefreshHeroIdentity(SoliderCfg hero)
    {
        bool isWei = hero.myLayer == WeiHeroLayer;
        heroNameBrush.sprite = isWei ? blueNameBrush : redNameBrush;
        hpFill.sprite = isWei ? blueHpFill : redHpFill;
        string name = hero.name;
        int suffix = name.IndexOf('(');
        if (suffix < 0) suffix = name.IndexOf('（');
        if (suffix > 0) name = name.Substring(0, suffix).TrimEnd();
        heroNameText.text = string.Join("\n", name.ToCharArray());
    }

    /// <summary>显示普通攻击的实际出手距离，不读取索敌范围。</summary>
    private void RefreshAttackDistance()
    {
        SkillCfg normal = null;
        foreach (int skillId in progress.Config.skill)
        {
            SkillCfg skill = SkillCfgConfig.Ins.SearchById(skillId);
            if (skill != null && skill.normal == 1) normal = skill;
        }
        attackDistanceText.text = normal != null ? normal.atkRange.ToString("0.##") : "0";
    }

    /// <summary>其他界面操作、送礼或发放经验时，同步当前武将的资产和成长信息。</summary>
    private void LateUpdate()
    {
        if (progress == null) return;
        if (displayedLevel != progress.Level || displayedCornerStar != progress.CornerStar)
            RefreshGrowth();
        else if (displayedExperience != owner.ExperiencePoints || displayedFragments != progress.Fragments)
            RefreshResources();
    }

    /// <summary>用玩家共享的丹书铁卷提升所选武将的等级。</summary>
    public void Upgrade()
    {
        if (progress != null && BattlePlayerManager.Instance.TryLevelUp(progress.PlayerUid, progress.HeroCfgId)) RefreshGrowth();
    }

    /// <summary>只扣除所选武将自己的碎片。</summary>
    public void StarUp()
    {
        if (progress != null && BattlePlayerManager.Instance.TryStarUp(progress.PlayerUid, progress.HeroCfgId)) RefreshGrowth();
    }

    /// <summary>只显示已养成的常驻属性，血量显示生命上限，忽略受伤及临时增益。</summary>
    private void RefreshGrowth()
    {
        displayedLevel = progress.Level;
        displayedCornerStar = progress.CornerStar;
        levelText.text = "Lv." + displayedLevel;
        starRewards.RefreshUnlocked();
        for (int i = 0; i < starImages.Length; i++)
        {
            starImages[i].sprite = starSteps[Mathf.Clamp(displayedCornerStar - HeroProgress.CornersPerStar * i, 0, HeroProgress.CornersPerStar)];
        }
        hpText.text = progress.MaxHp.ToString();
        hpFill.fillAmount = 1f;
        attackText.text = FormatGrowthStat(progress.Config.atk, progress.Attack, "0.##");
        moveSpeedText.text = FormatGrowthStat(progress.Config.moveSpeed, progress.MoveSpeed, "0.###");
        RefreshResources();
    }

    /// <summary>显示基础值和绿色的常驻养成增量，合计升级、星角和整星加成，隐藏显示精度内为零的增量。</summary>
    private static string FormatGrowthStat(float baseValue, float totalValue, string format)
    {
        string basic = baseValue.ToString(format);
        if (totalValue <= baseValue) return basic;

        // 转为十进制再相减，避免浮点误差影响移速小数末位的舍入。
        string bonus = ((decimal)totalValue - (decimal)baseValue).ToString(format);
        return bonus == "0" ? basic : $"{basic} <color=#63F58A>+{bonus}</color>";
    }

    /// <summary>显示持有量与下一次消耗，资源不足或达到上限时禁用按钮。</summary>
    private void RefreshResources()
    {
        displayedExperience = owner.ExperiencePoints;
        displayedFragments = progress.Fragments;
        int expCost = progress.LevelCost;
        int fragmentCost = progress.CornerStarCost;
        experienceText.text = displayedExperience + (expCost > 0 ? "/" + expCost : " 满级");
        fragmentText.text = displayedFragments + (fragmentCost > 0 ? "/" + fragmentCost : " 满星");
        upgradeButton.interactable = expCost > 0 && displayedExperience >= expCost;
        starUpButton.interactable = fragmentCost > 0 && displayedFragments >= fragmentCost;
    }
}
