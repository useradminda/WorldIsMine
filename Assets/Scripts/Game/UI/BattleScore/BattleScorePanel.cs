using UnityEngine;
using TMPro;

public class BattleScorePanel : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI totalPointText;

    public void SetScore(int totalScore)
    {
        if (totalPointText != null)
        {
            totalPointText.text = BattleScoreRule.FormatScore(totalScore);
        }
    }

}
