using UnityEngine;

/// <summary>为全局投石的火尾提供本次发射时刻，位移和朝向仍由战斗飞行器控制。</summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(MeshRenderer))]
public sealed class MoltenBoulder : MonoBehaviour
{
    private static readonly int LaunchId = Shader.PropertyToID("_BoulderLaunch");
    private static MaterialPropertyBlock properties;
    private MeshRenderer meshRenderer;

    /// <summary>首次创建时缓存渲染器。</summary>
    private void Awake()
    {
        meshRenderer = GetComponent<MeshRenderer>();
    }

    /// <summary>出池和延迟发射时重置尾焰长度，错开各颗石头的翻滚相位。</summary>
    private void OnEnable()
    {
        if (properties == null)
            properties = new MaterialPropertyBlock();

        float phase = (GetInstanceID() & 1023) * 0.006135923f;
        properties.SetVector(LaunchId, new Vector4(Time.time, phase, 1f, 0f));
        meshRenderer.SetPropertyBlock(properties);
    }
}