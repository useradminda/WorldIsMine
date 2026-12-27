using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 玩家信息子界面。挂在战场信息界面下，展示头像、名称、VIP 和头像框。
/// </summary>
public class PlayerInfoPanel : MonoBehaviour
{
    [SerializeField] private RawImage playerAvatar;
    [SerializeField] private Texture defaultAvatar;
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private TextMeshProUGUI vipLevelText;
    [SerializeField] private Image avatarFrame;
    [SerializeField] private Button VipTipButton;
    [SerializeField] private GameObject vipTipPanel;

    /// <summary>
    /// 绑定打开 VIP 详情的按钮。
    /// </summary>
    private void Awake()
    {
        VipTipButton.onClick.AddListener(OnClickVipTipButton);
    }

    /// <summary>
    /// 用玩家数据刷新头像、名称和 VIP 等级。头像框使用界面上挂好的图片。
    /// </summary>
    public void SetPlayerInfo(BattlePlayer player)
    {
        playerNameText.text = player.Name;
        vipLevelText.text = player.VipLevel.ToString();
        playerAvatar.texture = UITextureFactory.Load(player.AvatarAddress) ?? defaultAvatar;
        avatarFrame.enabled = true;
        vipTipPanel.SetActive(false);
    }

    /// <summary>
    /// 再次点击问号时收起页头提示。
    /// </summary>
    public void OnClickVipTipButton()
    {
        vipTipPanel.SetActive(!vipTipPanel.activeSelf);
    }
}
