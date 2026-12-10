using UnityEngine;
using UnityEngine.UI;

public class GameRulePanel : BasePanel
{
    [SerializeField] private Text ruleText;

    public void SetRule(string content)
    {
        if (ruleText != null)
        {
            ruleText.text = content;
        }
    }
}
