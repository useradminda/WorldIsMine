using UnityEngine;

/// <summary>全局投石命中时启动熔岩爆裂，回收仍由原落地特效计时器负责。</summary>
[RequireComponent(typeof(MeshRenderer))]
[DisallowMultipleComponent]
public sealed class MoltenImpact : MonoBehaviour
{
    private static readonly int ImpactStart = Shader.PropertyToID("_ImpactStart");
    private static MaterialPropertyBlock properties;
    private MeshRenderer target;
    private float angle;

    /// <summary>首次创建时取得共享网格的渲染器。</summary>
    private void Awake()
    {
        target = GetComponent<MeshRenderer>();
        angle = (GetInstanceID() % 360) * Mathf.Deg2Rad;
    }

    /// <summary>出池时重置时间并错开地裂和碎石方向，不消耗战斗逻辑的随机数。</summary>
    private void OnEnable()
    {
        if (properties == null)
            properties = new MaterialPropertyBlock();

        angle = Mathf.Repeat(angle + 2.39996f, Mathf.PI * 2f);
        properties.SetVector(ImpactStart, new Vector4(Time.time, 1f, Mathf.Cos(angle), Mathf.Sin(angle)));
        target.SetPropertyBlock(properties);
    }
}