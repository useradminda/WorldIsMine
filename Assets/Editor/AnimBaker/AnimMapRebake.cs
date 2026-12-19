using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

/// <summary>只重烘现有动画图，适用于修复坐骑或更新动作但保留原网格与美术资源的角色。</summary>
internal static class AnimMapRebake
{
    private const string SourceFolder = "Assets/ArtResources/Gm/Prefab";
    private const string OutputFolder = "Assets/AnimMapBaker";

    /// <summary>读取表格导出的武将记录。同名预制体只处理一次，排除两个阵营的吕布。</summary>
    internal static List<GameObject> TableHeroes()
    {
        var json = File.ReadAllText(Path.Combine(Application.streamingAssetsPath, "JsonData", "SoliderCfg.json"));
        var rows = JsonConvert.DeserializeObject<List<SoliderCfg>>(json);
        var names = rows.Where(row => row.unitType == 101 && row.name != "吕布" &&
                                     row.prefab != null && row.prefab.StartsWith("Soldier/Hero", StringComparison.Ordinal))
            .Select(row => Path.GetFileNameWithoutExtension(row.prefab))
            .Where(name => name != "Hero22_1").Distinct();
        return names.Select(name => Load<GameObject>($"{SourceFolder}/{name}.prefab")).ToList();
    }

    /// <summary>缺少源资源或对应的烘焙输出时停止，避免意外新建资源。</summary>
    private static T Load<T>(string path) where T : Object
    {
        var asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset == null)
            throw new InvalidOperationException($"找不到 {path}");
        return asset;
    }

    /// <summary>克隆源角色，隔离采样对场景中角色姿势和位置的影响。</summary>
    internal static GameObject CloneSource(GameObject source)
    {
        var root = Object.Instantiate(source);
        root.name = source.name;
        root.hideFlags = HideFlags.HideAndDontSave;
        root.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        root.transform.localScale = Vector3.one;
        root.SetActive(true);
        return root;
    }

    /// <summary>表内武将统一使用完整的坐骑预制体，只从场景参考节点读取局部变换。</summary>
    private static void AttachMount(GameObject root, Transform reference)
    {
        foreach (Transform child in root.transform)
        {
            if (AnimMapBaker.IsMount(child))
                child.gameObject.SetActive(false);
        }

        var prefab = Load<GameObject>($"{SourceFolder}/Mount2_1.prefab");
        var mount = Object.Instantiate(prefab, root.transform, false).transform;
        mount.name = prefab.name;
        mount.localPosition = reference ? reference.localPosition : new Vector3(0, -2.2f, 0);
        mount.localRotation = reference ? reference.localRotation : Quaternion.identity;
        mount.localScale = reference ? reference.localScale : Vector3.one * 1.1f;
    }

    /// <summary>旧版坐骑在根节点采样。只调整临时副本，防止子节点偏移随缩放重复计入。</summary>
    internal static void PrepareMountRenderer(GameObject root)
    {
        foreach (Transform mount in root.transform)
        {
            if (!mount.gameObject.activeInHierarchy || !mount.name.StartsWith("Mount2_1", StringComparison.Ordinal))
                continue;
            var skin = mount.GetComponentInChildren<SkinnedMeshRenderer>();
            if (skin == null || skin.transform == mount) continue;
            var atRoot = mount.gameObject.AddComponent<SkinnedMeshRenderer>();
            EditorUtility.CopySerialized(skin, atRoot);
            Object.DestroyImmediate(skin);
        }
    }

    /// <summary>按网格索引和逐顶点 UV 核对列顺序，允许合图产生的平移与缩放。</summary>
    private static void CheckVertexOrder(Mesh previous, Mesh sampled, int riderCount, int mountCount)
    {
        if (previous.vertexCount != sampled.vertexCount || !previous.triangles.SequenceEqual(sampled.triangles))
            throw new InvalidOperationException($"网格顶点数或三角形索引不匹配（旧 {previous.vertexCount}，新 {sampled.vertexCount}）。请核对模型、坐骑和附件。");

        var oldUV = previous.uv;
        var newUV = sampled.uv;
        if (oldUV.Length != previous.vertexCount || newUV.Length != previous.vertexCount)
            throw new InvalidOperationException("网格缺少完整的 UV，无法校验顶点顺序。");
        CheckUV(oldUV, newUV, 0, riderCount);
        CheckUV(oldUV, newUV, riderCount, mountCount);
        int offset = riderCount + mountCount;
        CheckUV(oldUV, newUV, offset, previous.vertexCount - offset);
    }

    /// <summary>分段归一化旧图集和源模型的 UV，避免把图集偏移误判为顶点重排。</summary>
    private static void CheckUV(Vector2[] oldUV, Vector2[] newUV, int start, int length)
    {
        if (length == 0) return;
        Vector2 oldMin = oldUV[start], oldMax = oldMin, newMin = newUV[start], newMax = newMin;
        for (int i = start; i < start + length; i++)
        {
            oldMin = Vector2.Min(oldMin, oldUV[i]);
            oldMax = Vector2.Max(oldMax, oldUV[i]);
            newMin = Vector2.Min(newMin, newUV[i]);
            newMax = Vector2.Max(newMax, newUV[i]);
        }
        for (int i = start; i < start + length; i++)
        {
            var before = Vector2.Scale(oldUV[i] - oldMin, newMax - newMin);
            var after = Vector2.Scale(newUV[i] - newMin, oldMax - oldMin);
            if ((before - after).sqrMagnitude > 1e-10f)
                throw new InvalidOperationException($"第 {i} 个顶点 UV 不匹配，请核对模型和网格顺序。");
        }
    }

    /// <summary>暂存校验通过的动画数据，成功后才修改原动画资源的像素。</summary>
    private static void Prepare(GameObject root, Dictionary<Texture2D, byte[]> updates)
    {
        string folder = $"{OutputFolder}/{root.name}";
        var oldMesh = Load<Mesh>($"{folder}/Mesh/{root.name}.mesh");
        var prefab = Load<GameObject>($"Assets/Resources/Soldier/{root.name}.prefab");
        var flow = prefab.GetComponentInChildren<ActionFlow>(true);
        if (flow == null || !prefab.GetComponentsInChildren<MeshFilter>(true).Any(f => f.sharedMesh == oldMesh))
            throw new InvalidOperationException("运行时预制体未引用对应的烘焙网格或动作组件。");

        using (var baker = new AnimMapBaker())
        {
            baker.SetAnimData(root, true);
            var clips = baker.Bake();
            if (clips.Count == 0 || clips.Count != flow.ActionDataList.Count)
                throw new InvalidOperationException($"动作数量不匹配（旧 {flow.ActionDataList.Count}，新 {clips.Count}）。");
            CheckVertexOrder(oldMesh, clips[0].MeshData, baker.RiderVertexCount, baker.MountVertexCount);
            foreach (var clip in clips)
            {
                var action = flow.ActionDataList.SingleOrDefault(a => a.ActionType == clip.ActionType);
                var image = Load<Texture2D>($"{folder}/AnimTexture/{clip.Name}.asset");
                if (action == null || action.Mat == null || action.Mat.GetTexture("_AnimMap") != image ||
                    Mathf.Abs(clip.AnimLen - action.AnimLen) > 0.0001f)
                    throw new InvalidOperationException($"{clip.Name} 动作时长或材质引用与旧预制体不符。");
                if (image.width != clip.AnimMapWidth || image.height != clip.AnimMapHeight ||
                    image.format != TextureFormat.RGBAHalf || image.mipmapCount != 1 || !image.isReadable)
                    throw new InvalidOperationException($"{clip.Name} 动画图尺寸、格式或读写设置不匹配。");
                updates.Add(image, clip.RawAnimMap);
            }
        }
    }

    /// <summary>先检查整批角色，再只写入各自已有的动画图。取消或检查失败时不落盘。</summary>
    internal static int Export(List<GameObject> sources, bool tableMode, Transform reference)
    {
        var updates = new Dictionary<Texture2D, byte[]>();
        try
        {
            for (int i = 0; i < sources.Count; i++)
            {
                var source = sources[i];
                if (EditorUtility.DisplayCancelableProgressBar("校验并烘焙动画图", source.name, (float)i / sources.Count))
                    throw new OperationCanceledException("已取消，未修改动画图。");
                var root = CloneSource(source);
                try
                {
                    if (tableMode)
                    {
                        AttachMount(root, reference);
                        // 与现有武将动画使用的单骨骼权重一致，避免编辑器画质影响导出结果。
                        foreach (var skin in root.GetComponentsInChildren<SkinnedMeshRenderer>())
                            skin.quality = SkinQuality.Bone1;
                    }
                    PrepareMountRenderer(root);
                    Prepare(root, updates);
                }
                catch (Exception e)
                {
                    throw new InvalidOperationException($"{source.name} 校验失败，整批未写入。{e.Message}", e);
                }
                finally
                {
                    Object.DestroyImmediate(root);
                }
            }
        }
        finally
        {
            EditorUtility.ClearProgressBar();
        }

        foreach (var entry in updates)
        {
            var texture = entry.Key;
            texture.LoadRawTextureData(entry.Value);
            texture.Apply(false, false);
            EditorUtility.SetDirty(texture);
            AssetDatabase.SaveAssetIfDirty(texture);
        }
        return updates.Count;
    }
}
