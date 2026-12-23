using UnityEngine;

/// <summary>万象天引的黑洞表现，供黑洞飞行器在生成和复用时同步吸引半径与持续时间。</summary>
[DisallowMultipleComponent]
public sealed class GravityVortex : MonoBehaviour
{
    [SerializeField] private MeshRenderer vortexRenderer;
    private static readonly int VortexId = Shader.PropertyToID("_Vortex");
    private static MaterialPropertyBlock properties;
    private const float MeshRadius = 10f;

    /// <summary>用本次技能的配置重置范围和时间轴，之后由着色器完成吸入和收束。</summary>
    public void Play(float radius, float lifetime)
    {
        transform.localScale = Vector3.one * (radius / MeshRadius);
        if (properties == null)
            properties = new MaterialPropertyBlock();

        properties.SetVector(VortexId, new Vector4(Time.time, lifetime, 0f, 0f));
        vortexRenderer.SetPropertyBlock(properties);
    }
}
