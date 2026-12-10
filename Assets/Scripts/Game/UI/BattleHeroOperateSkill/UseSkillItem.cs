using TMPro;
using UnityEngine.UI;
using UnityEngine;

public class UseSkillItem : MonoBehaviour
{
    [SerializeField] private RawImage heroIcon;
    [SerializeField] private TextMeshProUGUI heroNameText;
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private TextMeshProUGUI skillNameText;

    public void SetData(SoliderCfg heroCfg, string heroName, string playerName, string skillName)
    {
        if (heroIcon != null)
        {
            heroIcon.texture = heroCfg != null ? UITextureFactory.Load(heroCfg.headImg) : null;
        }
        if (heroNameText != null) heroNameText.text = heroName;
        if (playerNameText != null) playerNameText.text = playerName;
        if (skillNameText != null) skillNameText.text = skillName;
    }

    public void ClearData()
    {
        SetData(null, string.Empty, string.Empty, string.Empty);
    }
}

