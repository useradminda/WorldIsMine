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

    private readonly Mesh mesh;
    private readonly Material material;
    private readonly int layer;
    private readonly MaterialPropertyBlock properties = new MaterialPropertyBlock();
    private Matrix4x4[] matrices = new Matrix4x4[8];
    private Vector4[] poses = new Vector4[8];
    private int count;

    /// <summary>每组只绑定一次动作贴图，在整场战斗中重复使用实例数据缓冲。</summary>
    private HeroAfterimageBatch(Mesh mesh, Texture map, Material material, int layer)
    {
        this.mesh = mesh;
        this.material = material;
        this.layer = layer;
        properties.SetTexture(AnimMap, map);
    }

    /// <summary>将一帧姿势加入对应批次，超过容量时分批提交，兼容不支持实例化的设备。</summary>
    public static void Add(Mesh mesh, Texture map, Material material, int layer, in Matrix4x4 matrix, Vector4 pose)
    {
        var key = (mesh, map, material, layer);
        if (!batches.TryGetValue(key, out HeroAfterimageBatch batch))
        {
            batch = new HeroAfterimageBatch(mesh, map, material, layer);
            batches.Add(key, batch);
        }

        if (!SystemInfo.supportsInstancing || !material.enableInstancing)
        {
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

    /// <summary>一次提交当前批次的全部实例，禁用阴影和光照探针。</summary>
    private void Submit()
    {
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
