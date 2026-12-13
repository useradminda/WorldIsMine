using TMPro;
using UnityEngine;
using UnityEngine.UI;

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

    private Canvas hudCanvas;
    private RectTransform parentRect;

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

    private void SetCampVisual(ECampType campType)
    {
        if (redHeadImg != null) redHeadImg.SetActive(campType == ECampType.Red);
        if (blueHeadImg != null) blueHeadImg.SetActive(campType == ECampType.Blue);
        if (redHpSlider != null) redHpSlider.gameObject.SetActive(campType == ECampType.Red);
        if (blueHpSlider != null) blueHpSlider.gameObject.SetActive(campType == ECampType.Blue);
    }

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

    public void SetPlayer(BattlePlayer player)
    {
        if (playerNameText != null) playerNameText.text = player != null ? player.Name : string.Empty;
        if (playerAvatar != null)
        {
           // playerAvatar.texture = player == null ? null : UITextureFactory.Load(player.AvatarAddress);
        }
    }

    public void RefreshHp()
    {
        if (heroLogic != null) SetHp(heroLogic.Prop.Hp, heroLogic.Prop.MaxHp);
    }

    public void RefreshPosition(float deltaTime)
    {
        if (!gameObject.activeSelf || heroLogic == null || heroLogic.UnitView == null) return;
        refreshTimer -= deltaTime;
        if (refreshTimer > 0f) return;
        refreshTimer = refreshInterval;
        RefreshPosition(true);
    }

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

    public void Unbind()
    {
        heroLogic = null;
        hudCanvas = null;
        parentRect = null;
        gameObject.SetActive(false);
    }
}
