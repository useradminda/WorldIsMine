using UnityEngine;

/// <summary>关羽施放狂龙出海时记录刀气播放起点，对象池复用时从头播放，无需逐帧更新。</summary>
[RequireComponent(typeof(MeshRenderer))]
public sealed class CrimsonTideCast : MonoBehaviour
{
    private static readonly int CastTime = Shader.PropertyToID("_CastTime");
    private MeshRenderer meshRenderer;
    private MaterialPropertyBlock properties;

    /// <summary>仅在实例首次创建时缓存本对象的渲染数据。</summary>
    private void Awake()
    {
        meshRenderer = GetComponent<MeshRenderer>();
        properties = new MaterialPropertyBlock();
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

    /// <summary>提前回收时取消延迟操作，防止下一轮播放被打断。</summary>
    private void OnDisable()
    {
        CancelInvoke(nameof(HideTrail));
    }
}
