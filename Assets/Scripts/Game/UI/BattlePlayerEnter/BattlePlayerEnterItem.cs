using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BattlePlayerEnterItem : MonoBehaviour
{
    [SerializeField] private RawImage playerAvatar;
    [SerializeField] private TextMeshProUGUI playerNameText;

    public void SetData(string playerName, string avatarAddress)
    {
        //if (playerAvatar != null)
        //{
        //    playerAvatar.texture = string.IsNullOrEmpty(avatarAddress) ? null : UITextureFactory.Load(avatarAddress);
        //}

        if (playerNameText != null)
        {
            playerNameText.text = playerName ?? string.Empty;
        }
    }

    public void ClearData()
    {
        SetData(string.Empty, string.Empty);
    }
}
