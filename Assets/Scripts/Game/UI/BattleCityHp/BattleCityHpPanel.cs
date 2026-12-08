using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>显示红蓝双方城池当前血量、最大血量和血量条的 UI 面板。</summary>
public class BattleCityHpPanel : MonoBehaviour
{
    [SerializeField] private Slider redCityHpSlider;
    [SerializeField] private Slider blueCityHpSlider;
    [SerializeField] private TextMeshProUGUI redCityHpText;
    [SerializeField] private TextMeshProUGUI blueCityHpText;

    /// <summary>城池受到伤害时，血条持续抖动的时长。</summary>
    [SerializeField] private float damageShakeDuration = 0.15f;

    /// <summary>城池血条轻微抖动的像素幅度。</summary>
    [SerializeField] private float damageShakeAmplitude = 20f;

    private float redMaxHp;
    private float blueMaxHp;
    private float lastRedHp;
    private float lastBlueHp;
    private bool hasHpSnapshot;
    private RectTransform redSliderTransform;
    private RectTransform blueSliderTransform;
    private Vector2 redSliderOrigin;
    private Vector2 blueSliderOrigin;
    private Coroutine redShakeCoroutine;
    private Coroutine blueShakeCoroutine;

    /// <summary>缓存红蓝血条组件的初始位置，供抖动结束后恢复。</summary>
    private void Awake()
    {
        redSliderTransform = redCityHpSlider != null ? redCityHpSlider.transform as RectTransform : null;
        blueSliderTransform = blueCityHpSlider != null ? blueCityHpSlider.transform as RectTransform : null;
        if (redSliderTransform != null) redSliderOrigin = redSliderTransform.anchoredPosition;
        if (blueSliderTransform != null) blueSliderOrigin = blueSliderTransform.anchoredPosition;
    }

    /// <summary>停止血条抖动并恢复红蓝血条的初始位置。</summary>
    private void OnDestroy()
    {
        StopDamageShake();
    }

    /// <summary>停止红蓝城门血条抖动，并恢复血条到抖动前的位置。</summary>
    public void StopDamageShake()
    {
        StopShake(redSliderTransform, ref redShakeCoroutine, redSliderOrigin);
        StopShake(blueSliderTransform, ref blueShakeCoroutine, blueSliderOrigin);
    }

    /// <summary>清理本局城门血条，停止抖动并将血量显示归零，避免下一局沿用旧数字。</summary>
    public void ClearBattle()
    {
        StopDamageShake();
        hasHpSnapshot = false;
        redMaxHp = 0f;
        blueMaxHp = 0f;
        lastRedHp = 0f;
        lastBlueHp = 0f;
        SetHp(redCityHpSlider, redCityHpText, 0f, 0f);
        SetHp(blueCityHpSlider, blueCityHpText, 0f, 0f);
    }

    /// <summary>同时设置红蓝城池的当前血量和最大血量，并检测血量下降。</summary>
    public void SetCityHp(float redCurrent, float redMax, float blueCurrent, float blueMax)
    {
        if (hasHpSnapshot)
        {
            if (redCurrent < lastRedHp)
            {
                StartDamageShake(redSliderTransform, ref redShakeCoroutine, redSliderOrigin);
            }
            if (blueCurrent < lastBlueHp)
            {
                StartDamageShake(blueSliderTransform, ref blueShakeCoroutine, blueSliderOrigin);
            }
        }

        SetRedCityMaxHp(redMax);
        SetBlueCityMaxHp(blueMax);
        SetRedCityHp(redCurrent);
        SetBlueCityHp(blueCurrent);
        lastRedHp = redCurrent;
        lastBlueHp = blueCurrent;
        hasHpSnapshot = true;
    }

    /// <summary>设置红方城池最大血量，并同步红方 Slider 上限。</summary>
    public void SetRedCityMaxHp(float maxHp)
    {
        redMaxHp = Mathf.Max(0f, maxHp);
        if (redCityHpSlider != null) redCityHpSlider.maxValue = redMaxHp;
    }

    /// <summary>设置蓝方城池最大血量，并同步蓝方 Slider 上限。</summary>
    public void SetBlueCityMaxHp(float maxHp)
    {
        blueMaxHp = Mathf.Max(0f, maxHp);
        if (blueCityHpSlider != null) blueCityHpSlider.maxValue = blueMaxHp;
    }

    /// <summary>设置红方城池当前血量。</summary>
    public void SetRedCityHp(float currentHp)
    {
        SetHp(redCityHpSlider, redCityHpText, currentHp, redMaxHp);
    }

    /// <summary>设置蓝方城池当前血量。</summary>
    public void SetBlueCityHp(float currentHp)
    {
        SetHp(blueCityHpSlider, blueCityHpText, currentHp, blueMaxHp);
    }

    /// <summary>设置单个城池的血量条和文本。</summary>
    private void SetHp(Slider slider, TextMeshProUGUI text, float current, float max)
    {
        float safeMax = Mathf.Max(0f, max);
        float safeCurrent = Mathf.Clamp(current, 0f, safeMax);
        if (slider != null)
        {
            slider.wholeNumbers = true;
            slider.maxValue = safeMax;
            slider.value = safeCurrent;
        }
        if (text != null)
        {
            text.text = $"{Mathf.CeilToInt(safeCurrent)}/{Mathf.CeilToInt(safeMax)}";
        }
    }

    /// <summary>重新开始指定血条的伤害抖动。</summary>
    private void StartDamageShake(RectTransform target, ref Coroutine shakeCoroutine, Vector2 origin)
    {
        if (target == null) return;

        if (shakeCoroutine != null)
        {
            StopCoroutine(shakeCoroutine);
            shakeCoroutine = null;
        }

        target.anchoredPosition = origin;
        shakeCoroutine = StartCoroutine(ShakeSlider(target, origin));
    }

    /// <summary>抖动指定血条并让抖动幅度随时间衰减。</summary>
    private IEnumerator ShakeSlider(RectTransform target, Vector2 origin)
    {
        float duration = Mathf.Max(0f, damageShakeDuration);
        float elapsed = 0f;
        float amplitude = Mathf.Max(0f, damageShakeAmplitude);

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float progress = duration > 0f ? Mathf.Clamp01(elapsed / duration) : 1f;
            float decay = 1f - Mathf.SmoothStep(0f, 1f, progress);
            Vector2 offset = Random.insideUnitCircle * (amplitude * decay);
            target.anchoredPosition = origin + offset;
            yield return null;
        }

        target.anchoredPosition = origin;
    }

    /// <summary>停止指定血条的抖动协程并恢复初始位置。</summary>
    private void StopShake(RectTransform target, ref Coroutine shakeCoroutine, Vector2 origin)
    {
        if (shakeCoroutine != null)
        {
            StopCoroutine(shakeCoroutine);
            shakeCoroutine = null;
        }

        if (target != null) target.anchoredPosition = origin;
    }
}
