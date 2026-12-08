using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 玩家加入阵营的单条提示组件。
/// 挂在红方或蓝方入场节点上，只负责显示玩家头像和名称，队列与展示时长由 BattlePlayerEnterPanel 管理。
/// </summary>
public class BattlePlayerEnterItem : MonoBehaviour
{
    [SerializeField] private RawImage playerAvatar;
    [SerializeField] private TextMeshProUGUI playerNameText;

    /// <summary>显示加入阵营的玩家头像和名称。</summary>
    public void SetData(string playerName, string avatarAddress)
    {
        if (playerAvatar != null)
        {
            playerAvatar.texture = string.IsNullOrEmpty(avatarAddress) ? null : UITextureFactory.Load(avatarAddress);
        }

        if (playerNameText != null)
        {
            playerNameText.text = playerName ?? string.Empty;
        }
    }

    /// <summary>清空头像和名称。</summary>
    public void ClearData()
    {
        SetData(string.Empty, string.Empty);
    }
}
