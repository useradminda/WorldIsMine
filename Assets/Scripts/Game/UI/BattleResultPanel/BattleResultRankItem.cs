using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class BattleResultRankItem : MonoBehaviour
{
    [SerializeField] private TextMeshProUGUI rankText;
    [SerializeField] private RawImage playerAvatar;
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private TextMeshProUGUI rechargeText;
    [SerializeField] private TextMeshProUGUI sharedScoreText;
    [SerializeField] private TextMeshProUGUI victoryPointText;
    [SerializeField] private TextMeshProUGUI killCountText;

    /// <summary>填写结算排行的名次、头像、名称和各项成绩。</summary>
    public void Bind(int rank, BattlePlayer player)
    {
        if (rankText != null) rankText.text = rank.ToString();
        if (playerAvatar != null)
        {
            //playerAvatar.texture = string.IsNullOrEmpty(player.AvatarAddress)
            //    ? null
            //    : UITextureFactory.Load(player.AvatarAddress);
        }
        //if (playerNameText != null) playerNameText.text = player.Name;
        if (rechargeText != null) rechargeText.text = (player.RechargeCount + 1).ToString();
        if (sharedScoreText != null) sharedScoreText.text = player.SharedScore.ToString();
        if (victoryPointText != null) victoryPointText.text = player.VictoryPoint.ToString();
        if (killCountText != null) killCountText.text = player.KillCount.ToString();
    }
}
