using UnityEngine;

/// <summary>万象天引的黑洞表现，供黑洞飞行器在生成和复用时同步吸引半径与持续时间。</summary>
[DisallowMultipleComponent]
public sealed class GravityVortex : MonoBehaviour
{
    [SerializeField] private MeshRenderer vortexRenderer;
    private static readonly int VortexId = Shader.PropertyToID("_Vortex");
    private static MaterialPropertyBlock properties;
    private const float MeshRadius = 10f;

    /// <summary>出池时重置大小、排序和时间轴，小天体使用主天体的核心高度并绘制在涡盘上方。</summary>
    public void Play(float radius, float lifetime, float parentRadius = 0f)
    {
        transform.localScale = Vector3.one * (radius / MeshRadius);
        vortexRenderer.sortingOrder = parentRadius > 0f ? 1 : 0;
        if (properties == null)
            properties = new MaterialPropertyBlock();

        properties.SetVector(VortexId, new Vector4(Time.time, lifetime, parentRadius / MeshRadius, 0f));
        vortexRenderer.SetPropertyBlock(properties);
    }
}
