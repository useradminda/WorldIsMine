using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>按玩家和武将编号展示常驻属性、处理养成，不读取战场状态。</summary>
public class HeroInfoPanel : MonoBehaviour
{
    [SerializeField] private Transform HeroImgParent;
    [SerializeField] private HeroPortraitMotion portraitMotion;
    [SerializeField] private TextMeshProUGUI hpText;
    [SerializeField] private Image hpFill;
    [SerializeField] private TextMeshProUGUI attackText;
    [SerializeField] private TextMeshProUGUI attackRangeText;
    [SerializeField] private TextMeshProUGUI moveSpeedText;
    [SerializeField] private TextMeshProUGUI attackDistanceText;
    [SerializeField] private TextMeshProUGUI skillPowerText;
    [SerializeField] private TextMeshProUGUI experienceText;
    [SerializeField] private TextMeshProUGUI levelText;
    [SerializeField] private TextMeshProUGUI starText;
    [SerializeField] private Image[] starImages;
    [SerializeField] private Sprite[] starSteps;
    [SerializeField] private TextMeshProUGUI fragmentText;
    [SerializeField] private Button upgradeButton;
    [SerializeField] private Button starUpButton;

    private BattlePlayer owner;
    private HeroProgress progress;
    private int displayedLevel, displayedCornerStar, displayedExperience, displayedFragments;

    /// <summary>绑定养成操作。选定有效武将前禁止扣费。</summary>
    private void Awake()
    {
        upgradeButton.onClick.AddListener(Upgrade);
        starUpButton.onClick.AddListener(StarUp);
        if (progress == null) upgradeButton.interactable = starUpButton.interactable = false;
    }

    /// <summary>按玩家和武将编号打开养成信息，无需创建战斗单位或加入阵营。</summary>
    public bool SetHeroInfo(BattlePlayer player, int heroCfgId)
    {
        owner = player;
        progress = player == null ? null : BattlePlayerManager.Instance.GetHero(player.UId, heroCfgId);
        if (progress == null)
        {
            upgradeButton.interactable = starUpButton.interactable = false;
            HeroImgParent.gameObject.SetActive(false);
            return false;
        }

        HeroImgParent.gameObject.SetActive(true);
        if (portraitMotion != null) portraitMotion.Show(progress.Config, false);
        RefreshSkillRange();
        RefreshGrowth();
        return true;
    }

    /// <summary>从武将配置读取普攻范围和攻击距离，沿用战斗初始化时的普攻标记。</summary>
    private void RefreshSkillRange()
    {
        SkillCfg normal = null;
        foreach (int skillId in progress.Config.skill)
        {
            SkillCfg skill = SkillCfgConfig.Ins.SearchById(skillId);
            if (skill != null && skill.normal == 1) normal = skill;
        }
        attackRangeText.text = normal != null ? normal.searchRange.ToString() : "0";
        attackDistanceText.text = normal != null ? normal.atkRange.ToString() : "0";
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

    /// <summary>用玩家共享的经验丹提升所选武将的等级。</summary>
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
        starText.text = displayedCornerStar + "/" + StarUpCfgConfig.Ins.ConfigDataList.Count;
        for (int i = 0; i < starImages.Length; i++)
        {
            starImages[i].sprite = starSteps[Mathf.Clamp(displayedCornerStar - HeroProgress.CornersPerStar * i, 0, HeroProgress.CornersPerStar)];
        }
        hpText.text = progress.MaxHp.ToString();
        hpFill.fillAmount = 1f;
        attackText.text = progress.Attack.ToString("0.##");
        moveSpeedText.text = progress.MoveSpeed.ToString("0.###");
        skillPowerText.text = (progress.SkillPower * 100f).ToString("0.##") + "%";
        RefreshResources();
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
