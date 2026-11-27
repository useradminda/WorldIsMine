using TMPro;
using UnityEngine;
using UnityEngine.UI;


/// <summary>单个英雄头顶 HUD，显示血量、经验、星级、玩家头像、等级和玩家名称。</summary>
public class BattleHeroHudItem : MonoBehaviour
{
    [SerializeField] private Slider redHpSlider;
    [SerializeField] private Slider blueHpSlider;
    [SerializeField] private Slider experienceSlider;
    [SerializeField] private TextMeshProUGUI starText;
    [SerializeField] private RawImage playerAvatar;
    [SerializeField] private TextMeshProUGUI levelText;
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private Vector3 worldOffset = new Vector3(0f, 2.5f, 0f);
    [SerializeField] private bool faceCamera = true;

    [SerializeField] private GameObject redHeadImg;
    [SerializeField] private GameObject blueHeadImg;

    private UnitLogicBase heroLogic;
    private float refreshInterval;
    private float refreshTimer;
    // 缓存所属画布和父节点，用于将英雄世界位置转换为 UI 位置。
    private Canvas hudCanvas;
    private RectTransform parentRect;

    /// <summary>绑定英雄逻辑并设置 HUD 基础数据。</summary>
    public void Bind(UnitLogicBase logic, int level, int experience, int maxExperience, int stars, float positionRefreshInterval)
    {
        heroLogic = logic;
        refreshInterval = Mathf.Max(0f, positionRefreshInterval);
        refreshTimer = 0f;
        Canvas canvas = GetComponentInParent<Canvas>();
        hudCanvas = canvas != null ? canvas.rootCanvas : null;
        parentRect = transform.parent as RectTransform;
        if (logic != null)
        {
            SetHp(logic.Prop.Hp, logic.Prop.MaxHp);
            SetPlayer(logic.PlayerInfo);
            SetCampVisual(logic.CampType);
        }

        SetExperience(level, experience, maxExperience, stars);
        RefreshPosition(true);
        gameObject.SetActive(true);
    }

    /// <summary>按照英雄所属阵营显示对应头像框并隐藏另一阵营头像框。</summary>
    private void SetCampVisual(ECampType campType)
    {
        if (redHeadImg != null) redHeadImg.SetActive(campType == ECampType.Red);
        if (blueHeadImg != null) blueHeadImg.SetActive(campType == ECampType.Blue);
        if (redHpSlider != null) redHpSlider.gameObject.SetActive(campType == ECampType.Red);
        if (blueHpSlider != null) blueHpSlider.gameObject.SetActive(campType == ECampType.Blue);
    }

    /// <summary>设置英雄血条当前值和最大值。</summary>
    public void SetHp(int currentHp, int maxHp)
    {
        float safeMaxHp = Mathf.Max(1, maxHp);
        float safeCurrentHp = Mathf.Clamp(currentHp, 0, safeMaxHp);
        if (redHpSlider != null)
        {
            redHpSlider.minValue = 0f;
            redHpSlider.maxValue = safeMaxHp;
            redHpSlider.value = safeCurrentHp;
        }
        if (blueHpSlider != null)
        {
            blueHpSlider.minValue = 0f;
            blueHpSlider.maxValue = safeMaxHp;
            blueHpSlider.value = safeCurrentHp;
        }
    }

    /// <summary>设置英雄等级、经验和星级显示。</summary>
    public void SetExperience(int level, int experience, int maxExperience, int stars)
    {
        if (levelText != null) levelText.text = "Lv." + level.ToString();
        if (starText != null) starText.text = stars.ToString();
        if (experienceSlider != null)
        {
            experienceSlider.minValue = 0f;
            experienceSlider.maxValue = Mathf.Max(1, maxExperience);
            experienceSlider.value = Mathf.Clamp(experience, 0, Mathf.Max(1, maxExperience));
        }
    }

    /// <summary>设置归属玩家名称和玩家头像。</summary>
    public void SetPlayer(BattlePlayer player)
    {
        if (playerNameText != null) playerNameText.text = player != null ? player.Name : string.Empty;
        if (playerAvatar != null)
        {
            playerAvatar.texture = player == null ? null : UITextureFactory.Load(player.AvatarAddress);
        }
    }

    /// <summary>同步英雄当前血量。</summary>
    public void RefreshHp()
    {
        if (heroLogic != null) SetHp(heroLogic.Prop.Hp, heroLogic.Prop.MaxHp);
    }

    /// <summary>按配置频率刷新英雄 HUD 的世界位置。</summary>
    public void RefreshPosition(float deltaTime)
    {
        if (!gameObject.activeSelf || heroLogic == null || heroLogic.UnitView == null) return;
        refreshTimer -= deltaTime;
        if (refreshTimer > 0f) return;
        refreshTimer = refreshInterval;
        RefreshPosition(true);
    }

    /// <summary>立即将 HUD 放置到英雄模型上方并朝向相机。</summary>
    private void RefreshPosition(bool immediate)
    {
        if (heroLogic == null || heroLogic.UnitView == null) return;
        Vector3 worldPosition = heroLogic.UnitView.transform.position + worldOffset;
        Camera targetCamera = Camera.main;
        if (hudCanvas == null || hudCanvas.renderMode == RenderMode.WorldSpace)
        {
            transform.position = worldPosition;
            if (faceCamera && targetCamera != null) transform.forward = targetCamera.transform.forward;
            return;
        }

        if (targetCamera == null || parentRect == null) return;
        Vector2 screenPosition = targetCamera.WorldToScreenPoint(worldPosition);
        Camera uiCamera = hudCanvas.renderMode == RenderMode.ScreenSpaceOverlay
            ? null : hudCanvas.worldCamera;
        if (RectTransformUtility.ScreenPointToLocalPointInRectangle(
            parentRect, screenPosition, uiCamera, out Vector2 localPosition))
        {
            transform.localPosition = new Vector3(localPosition.x, localPosition.y, 0f);
            transform.localRotation = Quaternion.identity;
        }
    }

    /// <summary>解除英雄绑定并隐藏 HUD。</summary>
    public void Unbind()
    {
        heroLogic = null;
        hudCanvas = null;
        parentRect = null;
        gameObject.SetActive(false);
    }
}
