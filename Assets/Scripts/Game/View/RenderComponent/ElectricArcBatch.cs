using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>把同一感电预制体的电弧按共享网格和材质分批提交，不为每次传导实例化物体。</summary>
public static class ElectricArcBatch
{
    private static readonly Matrix4x4[] Matrices = new Matrix4x4[1023];
    private static readonly Dictionary<Transform, float> Active = new Dictionary<Transform, float>();
    private static Mesh mesh;
    private static Material material;
    private static int layer;
    private static string effectPath;

    /// <summary>首次使用时读取原预制体的共享资源，不支持实例化时交回普通对象池处理。</summary>
    public static bool Register(Transform target, string path, float scale)
    {
        if (!SystemInfo.supportsInstancing) return false;
        if (mesh == null || material == null)
        {
            GameObject prefab = Resources.Load<GameObject>(path);
            if (prefab == null || !prefab.TryGetComponent<MeshFilter>(out var filter)
                || !prefab.TryGetComponent<MeshRenderer>(out var renderer)) return false;
            mesh = filter.sharedMesh;
            material = renderer.sharedMaterial;
            layer = prefab.layer;
            effectPath = path;
        }
        if (path != effectPath || mesh == null || material == null || !material.enableInstancing)
            return false;
        Active[target] = scale;
        return true;
    }

    /// <summary>状态结束时移除电弧，避免单位回池后仍显示。</summary>
    public static void Unregister(Transform target)
    {
        Active.Remove(target);
    }

    /// <summary>战斗帧末依据最新单位矩阵集中绘制所有有效电弧。</summary>
    public static void Flush()
    {
        int count = 0;
        foreach (var item in Active)
        {
            Transform target = item.Key;
            if (!target || !target.gameObject.activeInHierarchy) continue;
            Matrices[count++] = target.localToWorldMatrix * Matrix4x4.Scale(Vector3.one * item.Value);
            if (count == Matrices.Length)
            {
                Draw(count);
                count = 0;
            }
        }
        if (count > 0) Draw(count);
    }

    /// <summary>沿用原感电材质和图层，关闭阴影及光照探针。</summary>
    private static void Draw(int count)
    {
        Graphics.DrawMeshInstanced(mesh, 0, material, Matrices, count, null,
            ShadowCastingMode.Off, false, layer, null, LightProbeUsage.Off);
    }

    /// <summary>销毁或重开时释放单位及资源引用。</summary>
    public static void Clear()
    {
        Active.Clear();
        mesh = null;
        material = null;
        effectPath = null;
    }
}
