using UnityEngine;

/// <summary>为狂龙出海设置刀气播放起点和攻击范围，对象池复用时从头播放。</summary>
[RequireComponent(typeof(MeshRenderer))]
public sealed class CrimsonTideCast : MonoBehaviour
{
    private static readonly int CastTime = Shader.PropertyToID("_CastTime");
    private MeshRenderer meshRenderer;
    private MaterialPropertyBlock properties;
    private Vector3 originalScale;

    /// <summary>仅在实例首次创建时缓存本对象的渲染数据。</summary>
    private void Awake()
    {
        meshRenderer = GetComponent<MeshRenderer>();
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
        meshRenderer.SetPropertyBlock(properties);
        Invoke(nameof(HideTrail), 1.1f);
    }

    /// <summary>余烬淡出后停止绘制，由战斗原有的回收逻辑管理对象生命周期。</summary>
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
