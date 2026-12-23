using UnityEngine;

/// <summary>红方武将共用的施法起手特效，每次出池时重新设置网格动画的起始时间。</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(MeshRenderer))]
public sealed class RedSkillCast : MonoBehaviour
{
    [SerializeField, InspectorName("施法光效渲染器")] private MeshRenderer castRenderer;
    private static readonly int CastStart = Shader.PropertyToID("_CastStart");
    private static MaterialPropertyBlock properties;

    /// <summary>只在激活时提交一次参数，播放交给着色器，到期由战斗对象池统一回收。</summary>
    private void OnEnable()
    {
        // 渲染器会复制参数块中的值，各个实例可以复用同一个写入缓冲。
        properties ??= new MaterialPropertyBlock();
        properties.SetFloat(CastStart, Time.time);
        castRenderer.SetPropertyBlock(properties);
    }
}
