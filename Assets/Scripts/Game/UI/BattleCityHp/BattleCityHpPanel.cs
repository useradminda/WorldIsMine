using System.Collections;
using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class BattleCityHpPanel : MonoBehaviour
{
    [SerializeField] private Slider redCityHpSlider;
    [SerializeField] private Slider blueCityHpSlider;
    [SerializeField] private TextMeshProUGUI redCityHpText;
    [SerializeField] private TextMeshProUGUI blueCityHpText;

    [SerializeField] private float damageShakeDuration = 0.15f;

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

    private void Awake()
    {
        redSliderTransform = redCityHpSlider != null ? redCityHpSlider.transform as RectTransform : null;
        blueSliderTransform = blueCityHpSlider != null ? blueCityHpSlider.transform as RectTransform : null;
        if (redSliderTransform != null) redSliderOrigin = redSliderTransform.anchoredPosition;
        if (blueSliderTransform != null) blueSliderOrigin = blueSliderTransform.anchoredPosition;
    }

    private void OnDestroy()
    {
        StopDamageShake();
    }

    public void StopDamageShake()
    {
        StopShake(redSliderTransform, ref redShakeCoroutine, redSliderOrigin);
        StopShake(blueSliderTransform, ref blueShakeCoroutine, blueSliderOrigin);
    }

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

    public void SetRedCityMaxHp(float maxHp)
    {
        redMaxHp = Mathf.Max(0f, maxHp);
        if (redCityHpSlider != null) redCityHpSlider.maxValue = redMaxHp;
    }

    public void SetBlueCityMaxHp(float maxHp)
    {
        blueMaxHp = Mathf.Max(0f, maxHp);
        if (blueCityHpSlider != null) blueCityHpSlider.maxValue = blueMaxHp;
    }

    public void SetRedCityHp(float currentHp)
    {
        SetHp(redCityHpSlider, redCityHpText, currentHp, redMaxHp);
    }

    public void SetBlueCityHp(float currentHp)
    {
        SetHp(blueCityHpSlider, blueCityHpText, currentHp, blueMaxHp);
    }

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
