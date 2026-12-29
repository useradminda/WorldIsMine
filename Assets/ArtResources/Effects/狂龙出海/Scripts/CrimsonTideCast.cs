using UnityEngine;

/// <summary>为狂龙出海的双龙和旧刀气设置播放起点与攻击范围，出池时从头播放。</summary>
[RequireComponent(typeof(MeshRenderer))]
public sealed class CrimsonTideCast : MonoBehaviour
{
    private static readonly int CastTime = Shader.PropertyToID("_CastTime");
    private static readonly int Flight = Shader.PropertyToID("_TwinFlight");
    [SerializeField, InspectorName("双龙飞行时长（秒）"), Range(0.5f, 2.5f)]
    [Tooltip("数值越大游动越慢。只调整双龙表现，矩形伤害仍在起手时结算。")]
    private float flightSeconds = 1.2f;
    [SerializeField, InspectorName("双龙交织幅度"), Range(0.75f, 1.3f)]
    private float weave = 1f;
    [SerializeField, InspectorName("绿电密度"), Range(0f, 1f)]
    private float lightning = 0.7f;
    private bool isTwin;
    private int castNumber;
    private MeshRenderer meshRenderer;
    private MaterialPropertyBlock properties;
    private Vector3 originalScale;

    /// <summary>仅在实例首次创建时缓存本对象的渲染数据。</summary>
    private void Awake()
    {
        meshRenderer = GetComponent<MeshRenderer>();
        isTwin = meshRenderer.sharedMaterial != null && meshRenderer.sharedMaterial.HasProperty(Flight);
        properties = new MaterialPropertyBlock();
        originalScale = transform.localScale;
    }

    /// <summary>以原始长五十、宽十为基准调整局部坐标，保留龙首高度和播放时长。</summary>
    public void FitRectangle(float length, float width, Vector3 forward)
    {
        transform.forward = forward;
        transform.localScale = Vector3.Scale(originalScale, new Vector3(width / 10f, 1f, length / 50f));
    }

    /// <summary>按游戏时间重新启动局部动画，保留同一渲染器上的其他属性。</summary>
    private void OnEnable()
    {
        meshRenderer.enabled = true;
        meshRenderer.GetPropertyBlock(properties);
        properties.SetFloat(CastTime, Time.timeSinceLevelLoad);
        float lifetime = 1.1f;
        if (isTwin)
        {
            float duration = Mathf.Clamp(flightSeconds, 0.5f, 2.5f);
            // 每次复用独立改变电弧形态，不消耗战斗随机数。
            float seed = ((GetInstanceID() + ++castNumber * 7919) & 65535) / 65536f;
            properties.SetVector(Flight, new Vector4(duration, weave, lightning, seed));
            lifetime = duration + 0.35f;
        }
        meshRenderer.SetPropertyBlock(properties);
        Invoke(nameof(HideTrail), lifetime);
    }

    /// <summary>余光淡出后停止绘制，由战斗原有的回收逻辑管理对象生命周期。</summary>
    private void HideTrail()
    {
        meshRenderer.enabled = false;
    }

    /// <summary>回收时还原尺寸并取消延迟操作，避免不同星级共用实例时互相影响。</summary>
    private void OnDisable()
    {
        CancelInvoke(nameof(HideTrail));
        transform.localScale = originalScale;
    }
}
