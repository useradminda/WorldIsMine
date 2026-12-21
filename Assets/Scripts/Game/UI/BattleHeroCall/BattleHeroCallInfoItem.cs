using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>展示红蓝阵营出场武将、等级、星级与征召玩家，并控制立绘溶解效果。</summary>
public class BattleHeroCallInfoItem : MonoBehaviour
{
    [SerializeField] private Image heroIcon;
    [SerializeField] private TextMeshProUGUI heroNameText;
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private TextMeshProUGUI levelText;
    [SerializeField] private BattleHeroStarRow starRow;
    [SerializeField] private CanvasGroup starGroup;
    [SerializeField, Range(0f, MaxDissolve)] private float dissolveProgress;

    private const float MaxDissolve = 0.95f;
    private Material runtimeHeroMaterial;
    private static readonly int DissolveProgressId = Shader.PropertyToID("_DissolveProgress");

    public float DissolveProgress
    {
        get => dissolveProgress;
        set
        {
            dissolveProgress = Mathf.Clamp(value, 0f, MaxDissolve);
            ApplyDissolveProgress();
        }
    }

    /// <summary>创建独立材质并初始化溶解进度。</summary>
    private void Awake()
    {
        if (heroIcon != null && heroIcon.material != null)
        {
            runtimeHeroMaterial = new Material(heroIcon.material);
            heroIcon.material = runtimeHeroMaterial;
        }

        ApplyDissolveProgress();
    }

    /// <summary>同步动画写入的溶解进度。</summary>
    private void OnDidApplyAnimationProperties()
    {
        ApplyDissolveProgress();
    }

    /// <summary>释放运行时材质。</summary>
    private void OnDestroy()
    {
        if (runtimeHeroMaterial != null)
        {
            Destroy(runtimeHeroMaterial);
            runtimeHeroMaterial = null;
        }
    }

    /// <summary>从征召玩家的成长记录读取武将等级和星级，并刷新立绘。</summary>
    public void SetData(int heroCfgId, SoliderCfg heroCfg, BattlePlayer player)
    {
        HeroProgress progress = player == null ? null : BattlePlayerManager.Instance.GetHero(player.UId, heroCfgId);
        levelText.text = "Lv." + (progress?.Level ?? 1);
        starRow.SetStars(progress?.Star ?? 0);
        if (heroNameText != null)
        {
            heroNameText.text = heroCfg != null ?  heroCfg.name : heroCfgId.ToString();
        }

        if (playerNameText != null)
        {
            playerNameText.text = player != null ?  player.Name + "征召" : string.Empty;
        }

        if (heroIcon != null && heroCfg != null && !string.IsNullOrWhiteSpace(heroCfg.bigImg))
        {
            heroIcon.sprite = Resources.Load<Sprite>(NormalizeResourcePath(heroCfg.bigImg));
        }
    }

    /// <summary>规范化资源路径并去掉图片扩展名。</summary>
    private string NormalizeResourcePath(string resourcePath)
    {
        string path = resourcePath.Replace('\\', '/').Trim();
        if (path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase))
        {
            path = path.Substring(0, path.Length - 4);
        }

        return path;
    }

    /// <summary>清除上一位武将的显示内容。</summary>
    public void ClearData()
    {
        levelText.text = string.Empty;
        starRow.SetStars(0);
        if (heroNameText != null) heroNameText.text = string.Empty;
        if (playerNameText != null) playerNameText.text = string.Empty;
        if (heroIcon != null) heroIcon.sprite = null;
    }

    /// <summary>重新触发出场动画。</summary>
    public void RestartDisplay()
    {
        gameObject.SetActive(false);
        gameObject.SetActive(true);
    }

    /// <summary>按征召动画的溶解进度同步立绘材质和整排星级的显隐。</summary>
    private void ApplyDissolveProgress()
    {
        float amount = Mathf.Clamp(dissolveProgress, 0f, MaxDissolve);
        starGroup.alpha = 1f - amount / MaxDissolve;
        if (runtimeHeroMaterial != null && runtimeHeroMaterial.HasProperty(DissolveProgressId))
        {
            runtimeHeroMaterial.SetFloat(DissolveProgressId, amount);
        }
    }
}
