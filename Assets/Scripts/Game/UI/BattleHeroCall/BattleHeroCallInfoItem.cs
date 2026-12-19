using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class BattleHeroCallInfoItem : MonoBehaviour
{
    [SerializeField] private Image heroIcon;
    [SerializeField] private TextMeshProUGUI heroNameText;
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField, Range(0f, 0.95f)] private float dissolveProgress;

    private Material runtimeHeroMaterial;
    private static readonly int DissolveProgressId = Shader.PropertyToID("_DissolveProgress");

    public float DissolveProgress
    {
        get => dissolveProgress;
        set
        {
            dissolveProgress = Mathf.Clamp(value, 0f, 0.95f);
            ApplyDissolveProgress();
        }
    }

    private void Awake()
    {
        if (heroIcon != null && heroIcon.material != null)
        {
            runtimeHeroMaterial = new Material(heroIcon.material);
            heroIcon.material = runtimeHeroMaterial;
        }

        ApplyDissolveProgress();
    }

    private void OnDidApplyAnimationProperties()
    {
        ApplyDissolveProgress();
    }

    private void OnDestroy()
    {
        if (runtimeHeroMaterial != null)
        {
            Destroy(runtimeHeroMaterial);
            runtimeHeroMaterial = null;
        }
    }

    public void SetData(int heroCfgId, SoliderCfg heroCfg, BattlePlayer player)
    {
        if (heroNameText != null)
        {
            heroNameText.text = heroCfg != null ?  heroCfg.name : heroCfgId.ToString();
        }

        if (playerNameText != null)
        {
            playerNameText.text = player != null ?  player.Name + "еїей" : string.Empty;
        }

        if (heroIcon != null && heroCfg != null && !string.IsNullOrWhiteSpace(heroCfg.bigImg))
        {
            heroIcon.sprite = Resources.Load<Sprite>(NormalizeResourcePath(heroCfg.bigImg));
        }
    }

    private string NormalizeResourcePath(string resourcePath)
    {
        string path = resourcePath.Replace('\\', '/').Trim();
        if (path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase))
        {
            path = path.Substring(0, path.Length - 4);
        }

        return path;
    }

    public void ClearData()
    {
        if (heroNameText != null) heroNameText.text = string.Empty;
        if (playerNameText != null) playerNameText.text = string.Empty;
        if (heroIcon != null) heroIcon.sprite = null;
    }

    public void RestartDisplay()
    {
        gameObject.SetActive(false);
        gameObject.SetActive(true);
    }

    private void ApplyDissolveProgress()
    {
        if (runtimeHeroMaterial != null && runtimeHeroMaterial.HasProperty(DissolveProgressId))
        {
            runtimeHeroMaterial.SetFloat(DissolveProgressId, Mathf.Clamp(dissolveProgress, 0f, 0.95f));
        }
    }
}
