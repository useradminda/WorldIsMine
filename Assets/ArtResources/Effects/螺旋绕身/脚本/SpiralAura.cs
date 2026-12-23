using UnityEngine;

/// <summary>为夏侯渊的气灼八荒记录本次施放时间，让复用的螺旋从起势重新播放。</summary>
[DisallowMultipleComponent]
public sealed class SpiralAura : MonoBehaviour
{
    [SerializeField] private MeshRenderer auraRenderer;
    private static readonly int StartId = Shader.PropertyToID("_AuraStart");
    private static MaterialPropertyBlock properties;

    /// <summary>首次创建和每次出池只写一次实例参数，绕身、上升与明暗变化由着色器完成。</summary>
    private void OnEnable()
    {
        if (properties == null)
            properties = new MaterialPropertyBlock();

        properties.SetFloat(StartId, Time.time);
        auraRenderer.SetPropertyBlock(properties);
    }
}
