using UnityEngine;

/// <summary>飞石出池时一次性提交弹道。着色器从当前石核位置还原火尾，不需要每帧采样。</summary>
public static class BoulderArc
{
    private static readonly int Launch = Shader.PropertyToID("_BoulderLaunch");
    private static readonly int Origin = Shader.PropertyToID("_ArcOrigin");
    private static readonly int Delta = Shader.PropertyToID("_ArcDelta");
    private static MaterialPropertyBlock properties;

    /// <summary>记录起点、全程位移和拱高。旧粒子预制体没有对应材质时仍按原方式显示。</summary>
    public static void Bind(Transform body, Vector3 start, Vector3 target, float height, float duration)
    {
        if (!body.TryGetComponent(out MeshRenderer renderer) ||
            renderer.sharedMaterial == null || !renderer.sharedMaterial.HasProperty(Origin))
            return;

        if (properties == null)
            properties = new MaterialPropertyBlock();

        Vector3 delta = target - start;
        float distanceSq = delta.x * delta.x + delta.z * delta.z;
        float phase = ((body.GetInstanceID() + Time.frameCount) & 1023) * 0.006135923f;
        properties.SetVector(Launch, new Vector4(Time.time, phase, Mathf.Max(.001f, duration), 0f));
        properties.SetVector(Origin, new Vector4(start.x, start.y, start.z, distanceSq > 0.0001f ? 1f / distanceSq : 0f));
        properties.SetVector(Delta, new Vector4(delta.x, delta.y, delta.z, height));
        renderer.SetPropertyBlock(properties);
        // 石核沿弹道转向时，弯曲的尾部可能超出原网格的局部包围盒。
        float reach = Mathf.Min(1f, 1f / Mathf.Max(.001f, duration)) * delta.magnitude + height + 12f;
        renderer.localBounds = new Bounds(Vector3.zero, Vector3.one * (2f * reach));
    }
}
