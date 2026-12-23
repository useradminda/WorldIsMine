using UnityEngine;

/// <summary>为天降神兵的每个落点选取共享雷电网格，出池时只提交一次播放时间。</summary>
[DisallowMultipleComponent]
public sealed class ReinforcementLightningCast : MonoBehaviour
{
    [SerializeField, InspectorName("雷电网格组件")] private MeshFilter meshFilter;
    [SerializeField, InspectorName("雷电渲染器")] private MeshRenderer meshRenderer;
    [SerializeField, InspectorName("随机雷形")] private Mesh[] variants;

    private const float Lifetime = 0.78f;
    private static readonly int StrikeTiming = Shader.PropertyToID("_StrikeTiming");
    private static readonly System.Random VariantRandom = new System.Random();
    private static MaterialPropertyBlock properties;

    /// <summary>每次激活都重新计时，使用独立的表现随机数，避免改变战斗随机序列。</summary>
    private void OnEnable()
    {
        meshFilter.sharedMesh = variants[VariantRandom.Next(variants.Length)];
        // 渲染器复制参数块内容，所有落点可以复用同一个写入缓冲。
        properties ??= new MaterialPropertyBlock();
        properties.SetVector(StrikeTiming, new Vector4(Time.time, 1f / Lifetime, 0f, 0f));
        meshRenderer.SetPropertyBlock(properties);
    }
}