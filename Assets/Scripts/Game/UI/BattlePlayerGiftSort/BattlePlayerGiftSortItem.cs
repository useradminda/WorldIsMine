using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BattlePlayerGiftSortItem : MonoBehaviour
{
    [SerializeField] private RawImage playerAvatar;
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private TextMeshProUGUI winPointText;

    public void SetData(BattlePlayer player)
    {
        if (playerAvatar != null)
        {
            //playerAvatar.texture = string.IsNullOrEmpty(player.AvatarAddress)
            //    ? null
            //    : UITextureFactory.Load(player.AvatarAddress);
        }

        if (playerNameText != null)
        {
            playerNameText.text = player.Name;
        }

        if (winPointText != null)
        {
            winPointText.text = player.VictoryPoint.ToString();
        }

        gameObject.SetActive(true);
    }

    public void ClearData()
    {
        if (playerAvatar != null)
        {
            //playerAvatar.texture = null;
        }

        if (playerNameText != null)
        {
            playerNameText.text = string.Empty;
        }

        if (winPointText != null)
        {
            winPointText.text = string.Empty;
        }

        gameObject.SetActive(false);
    }
}
