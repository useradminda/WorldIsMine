using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BattleSoldierCallInfoItem : MonoBehaviour
{
    [SerializeField] private RawImage soldierIcon;
    [SerializeField] private TextMeshProUGUI soldierNameText;

    [SerializeField] private TextMeshProUGUI playerNameText;

    public void SetData(int soldierCfgId, SoliderCfg soldierCfg, int count, BattlePlayer player, string iconPath)
    {
        if (soldierNameText != null)
        {
            string soldierName = soldierCfg != null ? soldierCfg.name : soldierCfgId.ToString();
            soldierNameText.text = soldierName + "x" + Mathf.Max(0, count);
        }

        if (playerNameText != null)
        {
            playerNameText.text = player != null ? player.Name : string.Empty;
        }

        if (soldierIcon != null)
        {
            soldierIcon.texture = UITextureFactory.Load(iconPath);
        }
    }

    public void ClearData()
    {
        if (soldierIcon != null) soldierIcon.texture = null;
        if (soldierNameText != null) soldierNameText.text = string.Empty;
        if (playerNameText != null) playerNameText.text = string.Empty;
    }

    public void RestartDisplay()
    {
        gameObject.SetActive(false);
        gameObject.SetActive(true);
    }
}
