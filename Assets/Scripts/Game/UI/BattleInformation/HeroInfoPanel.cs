using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 英雄信息子界面。挂在战场信息界面下，展示英雄属性和升级、升星操作。动态立绘放在 HeroImgParent 下。
/// </summary>
public class HeroInfoPanel : MonoBehaviour
{
    [SerializeField] private Transform HeroImgParent;
    [SerializeField] private TextMeshProUGUI hpText;
    [SerializeField] private TextMeshProUGUI attackText;
    [SerializeField] private TextMeshProUGUI attackRangeText;
    [SerializeField] private TextMeshProUGUI moveSpeedText;
    [SerializeField] private TextMeshProUGUI attackDistanceText;
    [SerializeField] private TextMeshProUGUI starText;
    [SerializeField] private TextMeshProUGUI fragmentText;
    [SerializeField] private Button upgradeButton;
    [SerializeField] private Button starUpButton;

    private UnitLogicBase heroLogic;

    /// <summary>
    /// 绑定升级和升星按钮。
    /// </summary>
    private void Awake()
    {
        upgradeButton.onClick.RemoveAllListeners();
        upgradeButton.onClick.AddListener(Upgrade);
        starUpButton.onClick.RemoveAllListeners();
        starUpButton.onClick.AddListener(StarUp);
    }

    /// <summary>
    /// 用英雄逻辑刷新血量、攻击、范围、速度、距离、星级。碎片数据尚未接入，先显示 0。
    /// </summary>
    public void SetHeroInfo(UnitLogicBase hero)
    {
        heroLogic = hero;
        HeroImgParent.gameObject.SetActive(true);
        RefreshView();
    }

    /// <summary>
    /// 英雄升级，并刷新当前界面。
    /// </summary>
    public void Upgrade()
    {
        heroLogic.UpgradeHeroLevel();
        RefreshView();
    }

    /// <summary>
    /// 英雄升星，并刷新当前界面。星级消耗数据尚未接入。
    /// </summary>
    public void StarUp()
    {
        heroLogic.UpgradeHeroStar();
        RefreshView();
    }

    /// <summary>
    /// 按当前英雄逻辑重写界面文本。
    /// </summary>
    private void RefreshView()
    {
        hpText.text = heroLogic.Prop.Hp + "/" + heroLogic.Prop.MaxHp;
        attackText.text = heroLogic.GetAttackDamage(1f).ToString();
        moveSpeedText.text = heroLogic.SoliderCfg.moveSpeed.ToString();
        starText.text = heroLogic.HeroStar.ToString();
        fragmentText.text = "0";

        SkillCfg skillCfg = heroLogic.NormalSkill != null ? heroLogic.NormalSkill.SkillCfg : null;
        attackRangeText.text = skillCfg != null ? skillCfg.searchRange.ToString() : "0";
        attackDistanceText.text = skillCfg != null ? skillCfg.atkRange.ToString() : "0";
    }
}
