using UnityEngine;
using UnityEngine.UI;

public class CampRankItem : MonoBehaviour
{
    [SerializeField] private Text rankText;
    [SerializeField] private Text playerNameText;
    [SerializeField] private Text victoryPointText;
    [SerializeField] private Image playerIcon;

    public void SetData(int rank, string playerName, int victoryPoint, Sprite icon)
    {
        rankText.text = rank.ToString();
        playerNameText.text = playerName;
        victoryPointText.text = victoryPoint.ToString();
        playerIcon.sprite = icon;
    }
}
