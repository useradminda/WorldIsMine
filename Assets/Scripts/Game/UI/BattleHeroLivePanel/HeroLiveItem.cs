using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// 英雄阵亡和复活提示项，负责切换已配置好的普通头像、灰度头像以及对应文本。
/// 该组件由 BattleHeroLivePanel 按阵营复用，头像资源由 Inspector 预先绑定。
/// </summary>
public class HeroLiveItem : MonoBehaviour
{
    [SerializeField] private RawImage greyHeadImg;
    [SerializeField] private RawImage normalHeadImg;
    [SerializeField] private TextMeshProUGUI beKillInfoText;
    [SerializeField] private TextMeshProUGUI beReliveText;
    [SerializeField] private TextMeshProUGUI playerNameText;

    /// <summary>检查提示项所需的 Inspector 引用，并清理初始显示内容。</summary>
    private void Awake()
    {
        if (greyHeadImg == null) Debug.LogError("HeroLiveItem 未绑定灰度头像 RawImage。", this);
        if (normalHeadImg == null) Debug.LogError("HeroLiveItem 未绑定普通头像 RawImage。", this);
        if (beKillInfoText == null) Debug.LogError("HeroLiveItem 未绑定阵亡文本。", this);
        if (beReliveText == null) Debug.LogError("HeroLiveItem 未绑定复活文本。", this);
        if (playerNameText == null) Debug.LogError("HeroLiveItem 未绑定玩家名称文本 PlayerNameText。", this);
        ClearData();
    }

    /// <summary>设置一次英雄阵亡或复活事件的显示内容。</summary>
    public void SetData(int heroCfgId, BattlePlayer player, bool isRevive, float reviveSeconds)
    {
        SoliderCfg heroCfg = SoliderCfgConfig.Ins.SearchById(heroCfgId);
        string heroName = heroCfg != null ? heroCfg.name : heroCfgId.ToString();
        string playerName = player != null ? player.Name : string.Empty;

        if (normalHeadImg != null) normalHeadImg.gameObject.SetActive(isRevive);
        if (greyHeadImg != null) greyHeadImg.gameObject.SetActive(!isRevive);
        if (beKillInfoText != null) beKillInfoText.gameObject.SetActive(!isRevive);
        if (beReliveText != null) beReliveText.gameObject.SetActive(isRevive);
        if (playerNameText != null) playerNameText.text = playerName;

        if (beKillInfoText != null)
        {
            int seconds = Mathf.Max(0, Mathf.CeilToInt(reviveSeconds));
            beKillInfoText.text = $"{heroName}阵亡\n{seconds}秒后复活";
        }

        if (beReliveText != null)
        {
            beReliveText.text = $"{heroName}复活";
        }

        if (normalHeadImg != null)
        {
            normalHeadImg.texture = heroCfg != null ? UITextureFactory.Load(heroCfg.headImg) : null;
        }
        if(greyHeadImg != null)
        {
            greyHeadImg.texture = heroCfg != null ? UITextureFactory.Load(heroCfg.headImg) : null;
        }
    }

    /// <summary>清理提示项文本并隐藏阵亡、复活两种状态的显示对象。</summary>
    public void ClearData()
    {
        if (normalHeadImg != null) normalHeadImg.gameObject.SetActive(false);
        if (greyHeadImg != null) greyHeadImg.gameObject.SetActive(false);
        if (beKillInfoText != null)
        {
            beKillInfoText.text = string.Empty;
            beKillInfoText.gameObject.SetActive(false);
        }
        if (beReliveText != null)
        {
            beReliveText.text = string.Empty;
            beReliveText.gameObject.SetActive(false);
        }
        if (playerNameText != null) playerNameText.text = string.Empty;
    }
}


