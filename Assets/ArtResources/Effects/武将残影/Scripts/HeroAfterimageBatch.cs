using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>战场武将共用的残影批次，相同网格、动作贴图、模板材质和图层可合并绘制。</summary>
public sealed class HeroAfterimageBatch
{
    private const int BatchLimit = 256;
    private static readonly int AnimMap = Shader.PropertyToID("_AnimMap");
    private static readonly int Pose = Shader.PropertyToID("_Pose");
    private static readonly Dictionary<(Mesh, Texture, Material, int), HeroAfterimageBatch> batches =
        new Dictionary<(Mesh, Texture, Material, int), HeroAfterimageBatch>();

    private static readonly int TrailPalette = Shader.PropertyToID("_TrailPalette");
    // 每种颜色占三个向量，按主体、亮边、暗边的顺序传给顶点着色器。
    private static readonly Vector4[] palette = new Vector4[18];
    private readonly HeroAfterimageSettings settings;
    private readonly Mesh mesh;
    private readonly Material material;
    private readonly int layer;
    private readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
    private Matrix4x4[] matrices = new Matrix4x4[8];
    private Vector4[] poses = new Vector4[8];
    private int count;

    /// <summary>每组只绑定一次动作贴图，在整场战斗中重复使用实例数据缓冲。</summary>
    private HeroAfterimageBatch(Mesh mesh, Texture map, Material material, int layer, HeroAfterimageSettings settings)
    {
        this.settings = settings;
        this.mesh = mesh;
        this.material = material;
        this.layer = layer;
        properties.SetTexture(AnimMap, map);
    }

    /// <summary>将一帧姿势加入对应批次，超过容量时分批提交，兼容不支持实例化的设备。</summary>
    public static void Add(Mesh mesh, Texture map, Material material, int layer, in Matrix4x4 matrix, Vector4 pose, HeroAfterimageSettings settings)
    {
        var key = (mesh, map, material, layer);
        if (!batches.TryGetValue(key, out HeroAfterimageBatch batch))
        {
            batch = new HeroAfterimageBatch(mesh, map, material, layer, settings);
            batches.Add(key, batch);
        }

        if (!SystemInfo.supportsInstancing || !material.enableInstancing)
        {
            batch.ApplyColors();
            batch.properties.SetVector(Pose, pose);
            Graphics.DrawMesh(mesh, matrix, material, layer, null, 0, batch.properties,
                ShadowCastingMode.Off, false, null, LightProbeUsage.Off);
            return;
        }

        if (batch.count == BatchLimit) batch.Submit();
        if (batch.count == batch.matrices.Length)
        {
            Array.Resize(ref batch.matrices, batch.count * 2);
            Array.Resize(ref batch.poses, batch.count * 2);
            // 属性块的数组首次赋值后长度固定，扩容时需重置并重新绑定贴图。
            batch.properties.Clear();
            batch.properties.SetTexture(AnimMap, map);
        }
        batch.matrices[batch.count] = matrix;
        batch.poses[batch.count] = pose;
        batch.count++;
    }

    /// <summary>视图更新结束后提交有残影的批次，未出场的武将不会产生绘制。</summary>
    public static void Flush()
    {
        foreach (HeroAfterimageBatch batch in batches.Values)
        {
            if (batch.count > 0) batch.Submit();
        }
    }

    /// <summary>将一个预设写入缓存，统一处理线性空间和伽马空间下的颜色。</summary>
    private static void SetTint(HeroAfterimageSettings.Tint tint, HeroTrailTint colors, bool linear)
    {
        int start = (int)tint * 3;
        palette[start] = linear ? colors.Body.linear : colors.Body;
        palette[start + 1] = linear ? colors.Highlight.linear : colors.Highlight;
        palette[start + 2] = linear ? colors.Edge.linear : colors.Edge;
    }

    /// <summary>提交前同步调色板，同一批次内每个武将通过采样参数选择配色。</summary>
    private void ApplyColors()
    {
        HeroAfterimageParameters p = settings.Parameters;
        bool linear = QualitySettings.activeColorSpace == ColorSpace.Linear;
        SetTint(HeroAfterimageSettings.Tint.Black, new HeroTrailTint(p.DarkColor, p.DarkColor, p.DarkColor), linear);
        SetTint(HeroAfterimageSettings.Tint.Gold, new HeroTrailTint(p.GoldColor, p.GoldHighlight, p.GoldEdge), linear);
        SetTint(HeroAfterimageSettings.Tint.Ice, p.Ice, linear);
        SetTint(HeroAfterimageSettings.Tint.Violet, p.Violet, linear);
        SetTint(HeroAfterimageSettings.Tint.Jade, p.Jade, linear);
        SetTint(HeroAfterimageSettings.Tint.Crimson, p.Crimson, linear);
        properties.SetVectorArray(TrailPalette, palette);
    }

    /// <summary>一次提交当前批次的全部实例，禁用阴影和光照探针。</summary>
    private void Submit()
    {
        ApplyColors();
        properties.SetVectorArray(Pose, poses);
        Graphics.DrawMeshInstanced(mesh, 0, material, matrices, count, properties,
            ShadowCastingMode.Off, false, layer, null, LightProbeUsage.Off);
        count = 0;
    }

    /// <summary>离开战斗时释放所有批次引用，避免下局继续持有旧资源。</summary>
    public static void Clear()
    {
        batches.Clear();
    }
}
