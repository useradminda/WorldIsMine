using UnityEngine;

/// <summary>对受击单位的表现节点施加短暂位置抖动，支持清场时立即还原。</summary>
public class ShakeComponent : MonoBehaviour
{
    private Transform shakeBody;

    [Header("抖动")]
    [SerializeField] private float shakeDuration = 0.4f;
    [SerializeField] private float shakeAmount = 0.06f;
    [SerializeField] private float shakeFrequency = 20f;

    private Vector3 originalPos;

    private float shakeTime;
    private bool shakeState;

    private Vector3 shakeAxis;

    /// <summary>缓存抖动节点及其初始局部位置。</summary>
    private void Awake()
    {
        shakeBody = transform;
        originalPos = shakeBody.localPosition;
    }

    /// <summary>按本次受击的幅度开始抖动。</summary>
    public void SetShake(float shakeAmount = 0.06f)
    {
        this.shakeAmount = shakeAmount;
        shakeTime = 0f;
        shakeState = true;

        shakeAxis = new Vector3(Random.Range(0.7f, 1f), 0f, Random.Range(0.7f, 1f)).normalized;
    }

    /// <summary>中止受击抖动，避免模型回收时保留最后一帧的偏移。</summary>
    public void ResetShake()
    {
        if (!shakeState)
            return;

        shakeState = false;
        shakeTime = 0f;
        shakeBody.localPosition = originalPos;
    }

    /// <summary>按时间衰减位移，结束时恢复初始位置。</summary>
    private void Update()
    {
        if (!shakeState)
            return;

        shakeTime += Time.deltaTime;
        float t = shakeTime / shakeDuration;
        if (t >= 1f)
        {
            ResetShake();
            return;
        }
        float decay = 1f - t;
        float wave = Mathf.Sin(shakeTime * shakeFrequency * Mathf.PI * 2f);
        Vector3 offset = decay * shakeAmount * wave * shakeAxis;
        shakeBody.localPosition = originalPos + offset;
    }
}

