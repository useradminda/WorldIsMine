using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>武将信息页分别展示同一技能的当前与下一档，以及独立叠加的两档属性奖励。</summary>
public sealed class HeroStarRewards : MonoBehaviour
{
    /// <summary>预制体中一个可点击的奖励位，名称固定显示在图标下方。</summary>
    [Serializable]
    private class Reward
    {
        public Button button;
        public Image frame;
        public Image icon;
        public TextMeshProUGUI label;
    }

    /// <summary>技能说明中的一个整星档位，星级与效果使用相同的高亮规则。</summary>
    [Serializable]
    private class SkillLine
    {
        public TextMeshProUGUI grade;
        public TextMeshProUGUI description;
    }

    [SerializeField] private Reward currentSkill;
    [SerializeField] private Reward nextSkill;
    [SerializeField] private GameObject advanceArrow;
    [SerializeField] private Reward twoStar;
    [SerializeField] private Reward fourStar;
    [SerializeField] private Material lockedRewardMaterial;
    [SerializeField] private Button detailMask;
    [SerializeField] private GameObject skillCard;
    [SerializeField] private TextMeshProUGUI skillTitle;
    [SerializeField] private SkillLine[] skillLines;
    [SerializeField] private GameObject attributeCard;
    [SerializeField] private TextMeshProUGUI detailTitle;
    [SerializeField] private TextMeshProUGUI detailText;

    private static readonly int[] SkillStars = { 1, 3, 5 };
    private static readonly Color32 InactiveText = new Color32(157, 163, 174, 255);
    private readonly Dictionary<string, Sprite> skillIcons = new Dictionary<string, Sprite>();
    private readonly Sprite[] stages = new Sprite[4];
    private HeroProgress hero;
    private int openedAttribute;
    private int displayedStar = -1;

    /// <summary>一次绑定两个技能入口和两项独立的属性预览。</summary>
    private void Awake()
    {
        currentSkill.button.onClick.AddListener(ShowSkills);
        nextSkill.button.onClick.AddListener(ShowSkills);
        twoStar.button.onClick.AddListener(() => ShowAttributes(2));
        fourStar.button.onClick.AddListener(() => ShowAttributes(4));
        detailMask.onClick.AddListener(HideDetail);
    }

    /// <summary>切换武将时读取图标映射和三档技能说明，零星沿用对应初阶图标的命名并追加基础版后缀。</summary>
    public void Bind(HeroProgress progress)
    {
        HideDetail();
        hero = progress;
        displayedStar = -1;
        if (skillIcons.Count == 0)
        {
            foreach (Sprite sprite in Resources.LoadAll<Sprite>("UIImgs/HeroSkill_Sprite"))
                skillIcons[sprite.name] = sprite;
        }

        HeroSkillIconCfg row = HeroSkillIconCfgConfig.Ins.SearchById(hero.HeroCfgId);
        skillTitle.text = row?.skillName ?? "武将技能";
        skillIcons.TryGetValue(row?.lowIcon + "_Base", out stages[0]);
        skillIcons.TryGetValue(row?.lowIcon ?? string.Empty, out stages[1]);
        skillIcons.TryGetValue(row?.midIcon ?? string.Empty, out stages[2]);
        skillIcons.TryGetValue(row?.highIcon ?? string.Empty, out stages[3]);
        int[] ids = hero.Config.starSkillIds;
        for (int i = 0; i < SkillStars.Length; i++)
        {
            int index = SkillStars[i] - 1;
            SkillCfg skill = ids != null && index < ids.Length ? SkillCfgConfig.Ins.SearchById(ids[index]) : null;
            skillLines[i].description.text = skill?.des ?? "暂无技能信息";
        }
    }

    /// <summary>整星变动时更新两区。二、四星沿用上一档技能，五星仅显示居中的当前技能。</summary>
    public void RefreshUnlocked()
    {
        if (displayedStar == hero.Star) return;
        displayedStar = hero.Star;
        int stage = 0;
        while (stage < SkillStars.Length && displayedStar >= SkillStars[stage]) stage++;
        bool max = stage == SkillStars.Length;

        currentSkill.icon.sprite = stages[stage];
        currentSkill.icon.enabled = stages[stage] != null;
        SetReward(currentSkill, max ? "满星技能" : "当前技能", true);
        advanceArrow.SetActive(!max);
        nextSkill.button.gameObject.SetActive(!max);
        if (!max)
        {
            nextSkill.icon.sprite = stages[stage + 1];
            nextSkill.icon.enabled = stages[stage + 1] != null;
            SetReward(nextSkill, $"{SkillStars[stage]}星解锁", false);
        }

        SetReward(twoStar, "2星解锁", displayedStar >= 2);
        SetReward(fourStar, "4星解锁", displayedStar >= 4);
        for (int i = 0; i < SkillStars.Length; i++)
        {
            Color color = i == stage - 1 ? Color.white : (Color)InactiveText;
            skillLines[i].grade.color = color;
            skillLines[i].description.color = color;
        }
        if (openedAttribute > 0) ShowAttributes(openedAttribute);
    }

    /// <summary>仅对未生效图标使用灰度材质，按钮保持可点以查看后续成长。</summary>
    private void SetReward(Reward reward, string label, bool active)
    {
        reward.frame.color = active ? new Color32(255, 201, 78, 255) : new Color32(108, 111, 118, 255);
        reward.icon.material = active ? null : lockedRewardMaterial;
        reward.label.text = label;
        reward.label.color = active ? new Color32(255, 225, 151, 255) : new Color32(196, 202, 214, 255);
    }

    /// <summary>点击任一技能图标均展示同一武将的三档提升。</summary>
    private void ShowSkills()
    {
        openedAttribute = 0;
        attributeCard.SetActive(false);
        skillCard.SetActive(true);
        detailMask.gameObject.SetActive(true);
    }

    /// <summary>只列出当前档位实际增加的属性，不重复计入通用星角成长。</summary>
    private void ShowAttributes(int star)
    {
        openedAttribute = star;
        var text = new StringBuilder();
        foreach (HeroStarBonusCfg row in HeroStarBonusCfgConfig.Ins.ConfigDataList)
        {
            if (row.heroCfgId != hero.HeroCfgId || row.star != star) continue;
            AddAttribute("血量", row.hpPct);
            AddAttribute("攻击力", row.atkPct);
            AddAttribute("移动速度", row.moveSpeedPct);
            break;
        }
        detailTitle.text = $"{star}星  专属属性提升  " + (hero.Star >= star ? "已解锁" : "未解锁");
        detailText.text = text.Length > 0 ? text.ToString() : "暂无专属加成";
        skillCard.SetActive(false);
        attributeCard.SetActive(true);
        detailMask.gameObject.SetActive(true);

        // 仅显示本档有加成的属性，数值沿用配置表的百分数。
        void AddAttribute(string label, float percent)
        {
            if (percent <= 0) return;
            if (text.Length > 0) text.AppendLine();
            text.Append(label).Append("  +").Append(percent.ToString("0.##")).Append('%');
        }
    }

    /// <summary>点击提示层或切换武将时收起说明。</summary>
    private void HideDetail()
    {
        openedAttribute = 0;
        detailMask.gameObject.SetActive(false);
    }
}
