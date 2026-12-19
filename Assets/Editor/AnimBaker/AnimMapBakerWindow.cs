using UnityEngine;
using UnityEditor;
using System.IO;
using System.Linq;
using System.Collections.Generic;

/// <summary>完整导出角色或仅更新动画图，支持按表烘焙使用同一坐骑的武将。</summary>
public class AnimMapBakerWindow : EditorWindow
{
    private const string BuiltInShader = "zxf/BuiltIn/AnimMapShader";
    private static readonly int MainTexID = Shader.PropertyToID("_MainTex");
    private static readonly int AnimMapID = Shader.PropertyToID("_AnimMap");
    private static readonly int AnimLenID = Shader.PropertyToID("_AnimLen");

    [SerializeField] private List<GameObject> _targetGoList = new List<GameObject>();
    [SerializeField] private bool _keepMainTexture = true;
    [SerializeField] private Transform _mountReference;
    private Vector2 _scroll;

    /// <summary>打开动画烘焙窗口。</summary>
    [MenuItem("Window/AnimMapBaker")]
    public static void ShowWindow()
    {
        GetWindow<AnimMapBakerWindow>("动画烘焙");
    }

    /// <summary>区分手动列表与武将表两种输入，避免批量操作误用手动列表。</summary>
    private void OnGUI()
    {
        _scroll = EditorGUILayout.BeginScrollView(_scroll);
        EditorGUILayout.LabelField("手动列表", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("添加带 Animation 的原始角色。骑将需带完整的 Horse 或 Mount2_1 子节点。", MessageType.Info);
        EditorGUILayout.BeginHorizontal();
        if (GUILayout.Button("Add")) _targetGoList.Add(null);
        using (new EditorGUI.DisabledScope(_targetGoList.Count == 0))
        {
            if (GUILayout.Button("Del")) _targetGoList.RemoveAt(_targetGoList.Count - 1);
        }
        EditorGUILayout.EndHorizontal();
        for (int i = 0; i < _targetGoList.Count; i++)
            _targetGoList[i] = (GameObject)EditorGUILayout.ObjectField(_targetGoList[i], typeof(GameObject), true);

        _keepMainTexture = EditorGUILayout.ToggleLeft("完整烘焙时保留已有主贴图", _keepMainTexture);
        using (new EditorGUI.DisabledScope(!_targetGoList.Any(go => go != null)))
        {
            if (GUILayout.Button("Bake · 完整烘焙"))
                RunExport(false, false);
            if (GUILayout.Button("仅重烘列表角色的动画图"))
                RunExport(true, false);
        }

        EditorGUILayout.Space();
        EditorGUILayout.LabelField("武将表批量导出", EditorStyles.boldLabel);
        EditorGUILayout.HelpBox("读取 SoliderCfg.json 中的武将，跳过吕布。使用 Gm/Prefab 原始角色及 Mount2_1。仅更新已有动画图，保留网格、材质、主贴图和预制体。", MessageType.Info);
        _mountReference = (Transform)EditorGUILayout.ObjectField("坐骑位置参考（可选）", _mountReference, typeof(Transform), true);
        EditorGUILayout.HelpBox(_mountReference
            ? $"使用参考节点的局部变换。位置 {_mountReference.localPosition}，旋转 {_mountReference.localEulerAngles}，缩放 {_mountReference.localScale}"
            : "默认位置 (0, -2.2, 0)，旋转 (0, 0, 0)，缩放 1.1。可拖入场景中武将下面的坐骑根节点。", MessageType.None);
        if (GUILayout.Button("一键重烘表内武将动画图（排除吕布）"))
            RunExport(true, true);
        EditorGUILayout.EndScrollView();
    }

    /// <summary>执行所选的导出方式，集中显示校验结果。</summary>
    private void RunExport(bool animationOnly, bool tableMode)
    {
        try
        {
            var targets = tableMode ? AnimMapRebake.TableHeroes() : _targetGoList.Where(go => go != null).Distinct().ToList();
            if (targets.Count == 0)
                throw new System.InvalidOperationException("没有找到可烘焙的角色。");
            if (animationOnly)
            {
                int count = AnimMapRebake.Export(targets, tableMode, _mountReference);
                Debug.Log($"动画烘焙完成，共 {targets.Count} 个角色，{count} 张动画图。");
                ShowNotification(new GUIContent($"成功更新 {count} 张动画图"));
                return;
            }

            foreach (var source in targets)
                BakeFull(source, _keepMainTexture);
            ShowNotification(new GUIContent($"完成 {targets.Count} 个角色的完整烘焙"));
        }
        catch (System.OperationCanceledException e)
        {
            ShowNotification(new GUIContent(e.Message));
        }
        catch (System.Exception e)
        {
            Debug.LogException(e);
            EditorUtility.DisplayDialog("烘焙失败", e.Message, "确定");
        }
    }

    /// <summary>完整导出时先验证图集布局，再更新对应资产，保留目录中的其他文件。</summary>
    internal static void BakeFull(GameObject source, bool keepMainTexture)
    {
        var shader = Shader.Find(BuiltInShader);
        if (shader == null) throw new System.InvalidOperationException($"未找到着色器 {BuiltInShader}");
        string name = source.name;
        string folder = $"Assets/AnimMapBaker/{name}";
        string mainPath = $"{folder}/MainTexture/{name}.png";
        string meshPath = $"{folder}/Mesh/{name}.mesh";
        var root = AnimMapRebake.CloneSource(source);
        try
        {
            using (var baker = new AnimMapBaker())
            {
                AnimMapRebake.PrepareMountRenderer(root);
                var atlas = baker.SetAnimData(root);
                var clips = baker.Bake();
                if (!clips.Any(c => c.ActionType == EActionType.wait))
                    throw new System.InvalidOperationException($"{name} 缺少待机动作。");

                var previous = AssetDatabase.LoadAssetAtPath<Mesh>(meshPath);
                var sampled = clips[0].MeshData;
                bool reuse = keepMainTexture && File.Exists(mainPath);
                if (reuse && (previous == null || previous.vertexCount != sampled.vertexCount ||
                              !previous.uv.SequenceEqual(sampled.uv)))
                    throw new System.InvalidOperationException($"{name} 缺少旧网格或图集 UV 不一致，已停止以保护主贴图。");

                foreach (string sub in new[] { "MainTexture", "AnimTexture", "Material", "Mesh", "Prefab" })
                    Directory.CreateDirectory($"{folder}/{sub}");
                AssetDatabase.Refresh();
                if (!reuse) SaveMainTex(atlas, mainPath);
                var main = AssetDatabase.LoadAssetAtPath<Texture2D>(mainPath);
                if (main == null) throw new System.InvalidOperationException($"无法加载主贴图 {mainPath}");
                if (previous != null)
                {
                    EditorUtility.CopySerialized(sampled, previous);
                    previous.name = name;
                    EditorUtility.SetDirty(previous);
                }
                else
                {
                    AssetDatabase.CreateAsset(sampled, meshPath);
                }
                SavePrefab(folder, name, previous ? previous : sampled, clips, shader, main);
            }
        }
        finally
        {
            DestroyImmediate(root);
        }
    }

    /// <summary>完整导出时更新网格和动作列表，保持两个运行入口的预制体一致。</summary>
    private static void SavePrefab(string folder, string name, Mesh mesh, List<BakedData> clips, Shader shader, Texture2D main)
    {
        var go = new GameObject(name);
        try
        {
            var renderer = go.AddComponent<MeshRenderer>();
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var flow = go.AddComponent<ActionFlow>();
            foreach (var clip in clips.GroupBy(c => c.ActionType).Select(group => group.First()))
            {
                var mat = SaveMat(folder, clip, shader, main);
                if (clip.ActionType == EActionType.wait) renderer.sharedMaterial = mat;
                flow.SetActionData(clip.ActionType, clip.AnimLen, mat);
            }
            AssetDatabase.SaveAssets();
            PrefabUtility.SaveAsPrefabAsset(go, $"{folder}/Prefab/{name}.prefab");
            PrefabUtility.SaveAsPrefabAsset(go, $"Assets/Resources/Soldier/{name}.prefab");
        }
        finally
        {
            DestroyImmediate(go);
        }
    }

    /// <summary>完整导出时更新动画图和材质，复用已有的资源引用及材质参数。</summary>
    private static Material SaveMat(string folder, BakedData data, Shader shader, Texture2D main)
    {
        string path = $"{folder}/AnimTexture/{data.Name}.asset";
        var tex = new Texture2D(data.AnimMapWidth, data.AnimMapHeight, TextureFormat.RGBAHalf, false);
        tex.LoadRawTextureData(data.RawAnimMap);
        tex.Apply(false, false);
        var existing = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        if (existing)
        {
            EditorUtility.CopySerialized(tex, existing);
            DestroyImmediate(tex);
            tex = existing;
            tex.name = data.Name;
            EditorUtility.SetDirty(tex);
        }
        else
        {
            AssetDatabase.CreateAsset(tex, path);
        }

        string matPath = $"{folder}/Material/{data.Name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
        if (!mat)
        {
            mat = new Material(shader);
            AssetDatabase.CreateAsset(mat, matPath);
        }
        mat.enableInstancing = true;
        mat.SetTexture(MainTexID, main);
        mat.SetTexture(AnimMapID, tex);
        mat.SetFloat(AnimLenID, data.AnimLen);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    /// <summary>首次导出或显式选择重建时写入主贴图，覆盖前将原图备份到工程资源目录外。</summary>
    private static void SaveMainTex(Texture2D tex, string path)
    {
        var readable = new Texture2D(tex.width, tex.height, TextureFormat.RGBA32, false);
        try
        {
            readable.SetPixels(tex.GetPixels());
            readable.Apply();
            if (File.Exists(path))
            {
                string backup = $"Backups/AnimMapBaker/{System.DateTime.Now:yyyyMMdd_HHmmss_fff}";
                Directory.CreateDirectory(backup);
                File.Copy(path, Path.Combine(backup, Path.GetFileName(path)));
            }
            File.WriteAllBytes(path, readable.EncodeToPNG());
            AssetDatabase.ImportAsset(path);
        }
        finally
        {
            DestroyImmediate(readable);
        }
    }
}
