using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class HeroLiveItem : MonoBehaviour
{
    [SerializeField] private RawImage greyHeadImg;
    [SerializeField] private RawImage normalHeadImg;
    [SerializeField] private TextMeshProUGUI beKillInfoText;
    [SerializeField] private TextMeshProUGUI beReliveText;
    [SerializeField] private TextMeshProUGUI playerNameText;

    private void Awake()
    {
        if (greyHeadImg == null) Debug.LogError("HeroLiveItem 未绑定灰度头像 RawImage。", this);
        if (normalHeadImg == null) Debug.LogError("HeroLiveItem 未绑定普通头像 RawImage。", this);
        if (beKillInfoText == null) Debug.LogError("HeroLiveItem 未绑定阵亡文本。", this);
        if (beReliveText == null) Debug.LogError("HeroLiveItem 未绑定复活文本。", this);
        if (playerNameText == null) Debug.LogError("HeroLiveItem 未绑定玩家名称文本 PlayerNameText。", this);
        ClearData();
    }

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

