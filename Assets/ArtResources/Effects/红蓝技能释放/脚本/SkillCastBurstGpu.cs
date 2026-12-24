using UnityEngine;

/// <summary>红蓝技能释放共用的播放入口，出池时设置本次起点、阵营和朝向，动画由顶点着色器播放。</summary>
[ExecuteAlways, DisallowMultipleComponent, RequireComponent(typeof(MeshRenderer))]
public sealed class SkillCastBurstGpu : MonoBehaviour
{
    [SerializeField, InspectorName("施法渲染器")] private MeshRenderer castRenderer;
    [SerializeField, InspectorName("蓝色版本")] private bool blue;
    private static readonly int CastData = Shader.PropertyToID("_CastData");
    private static MaterialPropertyBlock properties;

    /// <summary>激活时重播，编辑器中显示爆发帧。只改变特效朝向，不消耗战斗随机数。</summary>
    private void OnEnable()
    {
        float start = Application.IsPlaying(gameObject) ? Time.time : -0.16f;
        float angle = start < 0f ? 0f : (GetInstanceID() % 360) * Mathf.Deg2Rad + start * 5.7f;
        properties ??= new MaterialPropertyBlock();
        properties.SetVector(CastData, new Vector4(start, blue ? 1f : 0f, Mathf.Cos(angle), Mathf.Sin(angle)));
        castRenderer.SetPropertyBlock(properties);
    }
}
