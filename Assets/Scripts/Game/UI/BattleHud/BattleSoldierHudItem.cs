using TMPro;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>一组士兵共用的头顶 HUD，显示该组士兵总血量和归属玩家名称。</summary>
public class BattleSoldierHudItem : MonoBehaviour
{
    [SerializeField] private Slider redHpSlider;
    [SerializeField] private Slider blueHpSlider;
    [SerializeField] private TextMeshProUGUI playerNameText;
    [SerializeField] private Vector3 worldOffset = new Vector3(0f, 2f, 0f);
    [SerializeField] private bool faceCamera = true;
    [SerializeField] private float positionLerpSpeed = 12f;

    private readonly List<UnitLogicBase> soldierLogics = new List<UnitLogicBase>();
    private int initialSoldierCount;
    private int aliveSoldierCount;
    private Canvas hudCanvas;
    private RectTransform parentRect;
    private bool hasPosition;
    private Vector3 lastCameraPosition;
    private Quaternion lastCameraRotation;
    private bool hasCameraPose;

    /// <summary>绑定一组士兵并初始化总血量显示。</summary>
    public void Bind(IList<UnitLogicBase> logics, BattlePlayer player, float positionRefreshInterval)
    {
        soldierLogics.Clear();
        for (int i = 0; i < logics.Count; i++)
        {
            if (logics[i] != null) soldierLogics.Add(logics[i]);
        }
        initialSoldierCount = soldierLogics.Count;
        aliveSoldierCount = initialSoldierCount;

        Canvas canvas = GetComponentInParent<Canvas>();
        hudCanvas = canvas != null ? canvas.rootCanvas : null;
        parentRect = transform.parent as RectTransform;
        if (playerNameText != null) playerNameText.text = player != null ? player.Name : string.Empty;
        if (soldierLogics.Count > 0) SetCampVisual(soldierLogics[0].CampType);
        RefreshHp();
        RefreshPosition(true, 0f);
        gameObject.SetActive(true);
    }

    /// <summary>按照士兵所属阵营显示对应血条并隐藏另一阵营血条。</summary>
    private void SetCampVisual(ECampType campType)
    {
        if (redHpSlider != null) redHpSlider.gameObject.SetActive(campType == ECampType.Red);
        if (blueHpSlider != null) blueHpSlider.gameObject.SetActive(campType == ECampType.Blue);
    }

    /// <summary>根据组内存活士兵数量刷新数量血条。</summary>
    public void RefreshHp()
    {
        if (aliveSoldierCount <= 0)
        {
            gameObject.SetActive(false);
        }

        if (redHpSlider != null)
        {
            redHpSlider.minValue = 0f;
            redHpSlider.maxValue = Mathf.Max(1, initialSoldierCount);
            redHpSlider.value = aliveSoldierCount;
        }

        if (blueHpSlider != null)
        {
            blueHpSlider.minValue = 0f;
            blueHpSlider.maxValue = Mathf.Max(1, initialSoldierCount);
            blueHpSlider.value = aliveSoldierCount;
        }
    }

    /// <summary>从当前士兵组中移除指定士兵并刷新总血量。</summary>
    public void RemoveSoldier(UnitLogicBase soldierLogic)
    {
        if (soldierLogics.Remove(soldierLogic))
        {
            aliveSoldierCount = Mathf.Max(0, aliveSoldierCount - 1);
        }
        RefreshHp();
    }

    /// <summary>每帧刷新士兵组 HUD 的实时中心位置。</summary>
    public void RefreshPosition(float deltaTime)
    {
        if (!gameObject.activeSelf) return;
        RefreshPosition(false, deltaTime);
    }

    /// <summary>将 HUD 放置到所有存活士兵模型位置的平均点。</summary>
    private void RefreshPosition(bool immediate, float deltaTime)
    {
        Vector3 position = Vector3.zero;
        int count = 0;
        for (int i = soldierLogics.Count - 1; i >= 0; i--)
        {
            UnitLogicBase logic = soldierLogics[i];
            if (logic == null || logic.IsDead || logic.UnitView == null)
            {
                continue;
            }

            position += logic.UnitView.transform.position;
            count++;
        }

        if (count == 0)
        {
            gameObject.SetActive(false);
            return;
        }

        Vector3 worldPosition = position / count + worldOffset;
        Camera targetCamera = Camera.main;
        bool cameraMoved = HasCameraMoved(targetCamera);
        immediate |= cameraMoved;
        if (hudCanvas == null || hudCanvas.renderMode == RenderMode.WorldSpace)
        {
            transform.position = SmoothPosition(transform.position, worldPosition, immediate, deltaTime);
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
            Vector3 targetLocalPosition = new Vector3(localPosition.x, localPosition.y, 0f);
            transform.localPosition = SmoothPosition(transform.localPosition, targetLocalPosition, immediate, deltaTime);
            transform.localRotation = Quaternion.identity;
        }
    }

    /// <summary>检测镜头是否发生位移或旋转，镜头移动时关闭 HUD 平滑过渡。</summary>
    private bool HasCameraMoved(Camera targetCamera)
    {
        if (targetCamera == null)
        {
            return false;
        }

        bool moved = hasCameraPose
            && ((targetCamera.transform.position - lastCameraPosition).sqrMagnitude > 0.000001f
                || Quaternion.Angle(targetCamera.transform.rotation, lastCameraRotation) > 0.01f);
        lastCameraPosition = targetCamera.transform.position;
        lastCameraRotation = targetCamera.transform.rotation;
        hasCameraPose = true;
        return moved;
    }

    /// <summary>仅在士兵自身移动时平滑跟随，镜头移动时直接贴合目标位置。</summary>
    private Vector3 SmoothPosition(Vector3 current, Vector3 target, bool immediate, float deltaTime)
    {
        if (immediate || !hasPosition || positionLerpSpeed <= 0f)
        {
            hasPosition = true;
            return target;
        }

        float factor = 1f - Mathf.Exp(-positionLerpSpeed * Mathf.Max(0f, deltaTime));
        hasPosition = true;
        return Vector3.LerpUnclamped(current, target, factor);
    }

    /// <summary>清理士兵组绑定并隐藏 HUD。</summary>
    public void Unbind()
    {
        soldierLogics.Clear();
        hudCanvas = null;
        parentRect = null;
        hasPosition = false;
        hasCameraPose = false;
        initialSoldierCount = 0;
        aliveSoldierCount = 0;
        gameObject.SetActive(false);
    }
}
