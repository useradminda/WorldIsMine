using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>战场武将的头顶信息条，跟随单位并显示所属玩家的武将成长进度。</summary>
public class BattleHeroHudItem : MonoBehaviour
{
    [SerializeField] private Slider redHpSlider;
    [SerializeField] private Slider blueHpSlider;
    [SerializeField] private Slider experienceSlider;
    [SerializeField] private BattleHeroStarRow starRow;
    [SerializeField] private RawImage playerAvatar;
    [SerializeField] private TextMeshProUGUI levelText;
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private Vector3 worldOffset = new Vector3(0f, 2.5f, 0f);
    [SerializeField] private bool faceCamera = true;

    [SerializeField] private GameObject redHeadImg;
    [SerializeField] private GameObject blueHeadImg;

    private UnitLogicBase heroLogic;
    private BattlePlayer boundPlayer;
    private HeroProgress progress;
    private float refreshInterval;
    private float refreshTimer;

    private Canvas hudCanvas;
    private RectTransform parentRect;

    /// <summary>绑定战斗单位和召唤玩家，头顶等级与星阶独立于当前战斗属性。</summary>
    public void Bind(UnitLogicBase logic, int level, int experience, int maxExperience, int cornerStar, float positionRefreshInterval)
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
            SetCampVisual(logic.CampType);
        }

        SetPlayer(logic?.PlayerInfo);
        if (progress == null) SetExperience(level, experience, maxExperience, cornerStar);
        RefreshPosition(true);
        gameObject.SetActive(true);
    }

    /// <summary>切换所属阵营的血条和头像框。</summary>
    private void SetCampVisual(ECampType campType)
    {
        if (redHeadImg != null) redHeadImg.SetActive(campType == ECampType.Red);
        if (blueHeadImg != null) blueHeadImg.SetActive(campType == ECampType.Blue);
        if (redHpSlider != null) redHpSlider.gameObject.SetActive(campType == ECampType.Red);
        if (blueHpSlider != null) blueHpSlider.gameObject.SetActive(campType == ECampType.Blue);
    }

    /// <summary>同步两种阵营血条的当前值和上限。</summary>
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

    /// <summary>更新头顶等级、经验和星角显示。</summary>
    public void SetExperience(int level, int experience, int maxExperience, int cornerStar)
    {
        if (levelText != null) levelText.text = "Lv." + level.ToString();
        starRow.SetCornerStar(cornerStar);
        if (experienceSlider != null)
        {
            experienceSlider.minValue = 0f;
            experienceSlider.maxValue = Mathf.Max(1, maxExperience);
            experienceSlider.value = Mathf.Clamp(experience, 0, Mathf.Max(1, maxExperience));
        }
    }

    /// <summary>只更新头顶等级与星阶，保留本次出场的战斗数值。</summary>
    private void RefreshProgress()
    {
        SetExperience(progress.Level, 0, 1, progress.CornerStar);
    }

    /// <summary>条目复用、更换玩家或销毁时解绑，避免旧记录继续更新界面。</summary>
    private void UnbindProgress()
    {
        if (progress != null) progress.Changed -= RefreshProgress;
        progress = null;
        boundPlayer = null;
    }

    /// <summary>界面随场景销毁时释放对玩家养成记录的订阅。</summary>
    private void OnDestroy()
    {
        UnbindProgress();
    }

    /// <summary>显示当前召唤玩家，并订阅该玩家对应武将的等级和星阶。</summary>
    public void SetPlayer(BattlePlayer player)
    {
        UnbindProgress();
        boundPlayer = player;
        if (heroLogic != null && player != null)
        {
            progress = BattlePlayerManager.Instance.GetHero(player.UId, heroLogic.SoliderCfg.id);
        }
        if (progress != null)
        {
            progress.Changed += RefreshProgress;
            RefreshProgress();
        }
        else
        {
            starRow.SetCornerStar(0);
        }
        if (playerNameText != null) playerNameText.text = player != null ? player.Name : string.Empty;
        if (playerAvatar != null)
        {
           // playerAvatar.texture = player == null ? null : UITextureFactory.Load(player.AvatarAddress);
        }
    }

    /// <summary>根据当前战斗单位刷新血条。</summary>
    public void RefreshHp()
    {
        if (heroLogic != null) SetHp(heroLogic.Prop.Hp, heroLogic.Prop.MaxHp);
    }

    /// <summary>按设置的频率跟随单位，并同步战斗中更换的所属玩家。</summary>
    public void RefreshPosition(float deltaTime)
    {
        if (!gameObject.activeSelf || heroLogic == null || heroLogic.UnitView == null) return;
        if (heroLogic.PlayerInfo != boundPlayer) SetPlayer(heroLogic.PlayerInfo);
        refreshTimer -= deltaTime;
        if (refreshTimer > 0f) return;
        refreshTimer = refreshInterval;
        RefreshPosition(true);
    }

    /// <summary>将武将的世界坐标转换为头顶信息条的显示位置。</summary>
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

    /// <summary>回收武将头顶条目时断开所有数据源。</summary>
    public void Unbind()
    {
        UnbindProgress();
        heroLogic = null;
        hudCanvas = null;
        parentRect = null;
        gameObject.SetActive(false);
    }
}
