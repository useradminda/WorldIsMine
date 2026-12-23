using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Grid = HeroPortraitMotion.PreviewGrid;

/// <summary>为召唤和英雄信息页调整每位武将的顶点动画，在编辑模式下预览并按需保存。</summary>
public sealed class HeroPortraitEditorWindow : EditorWindow
{
    private const string SettingsPath = "Assets/ArtResources/UI/HeroPortraitSettings.asset";
    private const string DefaultsPath = "Assets/Editor/HeroPortraitDefaults.asset";
    private static readonly string[] Movement = { "period", "lift", "sway", "nod", "swing", "windPeriod", "entrance" };
    private static readonly string[] Head = { "face" }, Belt = { "belt" }, Weapon = { "tail", "grip", "tip" },
        Hand = { "hand" }, Flow = { "start", "bend", "end" };

    [SerializeField] private HeroPortraitSettings draft;
    [SerializeField] private string[] original;
    [SerializeField] private int index, part;
    [SerializeField] private bool showGrid, showPoints, paused, summon = true;
    [SerializeField] private float seconds;
    private HeroPortraitSettings source, defaults;
    private SerializedObject editing;
    private SerializedProperty profiles;
    private HeroPortraitPreview preview;
    private readonly HashSet<int> changed = new HashSet<int>();
    private string[] names, parts;
    private int[] ids;
    private Vector2 scroll;
    private double lastUpdate;
    [System.NonSerialized] private bool comparing;

    /// <summary>打开可停靠的立绘编辑器。</summary>
    [MenuItem("工具/武将立绘编辑器")]
    private static void Open() => GetWindow<HeroPortraitEditorWindow>("武将立绘编辑器");

    /// <summary>建立独立草稿，在脚本重载后尽量保留尚未保存的调整。</summary>
    private void OnEnable()
    {
        minSize = new Vector2(800, 560);
        source = AssetDatabase.LoadAssetAtPath<HeroPortraitSettings>(SettingsPath);
        defaults = AssetDatabase.LoadAssetAtPath<HeroPortraitSettings>(DefaultsPath);
        if (!source) return;
        if (!draft) draft = Instantiate(source);
        // 草稿只需隐藏且不落盘，保留属性编辑权限，脚本重载后也解除旧草稿的只读状态。
        draft.hideFlags = HideFlags.HideInHierarchy | HideFlags.DontSave;
        editing = new SerializedObject(draft);
        profiles = editing.FindProperty("heroes");
        int count = profiles.arraySize;
        if (count == 0) return;
        names = new string[count];
        ids = new int[count];
        if (original == null || original.Length != count) original = new string[count];
        for (int i = 0; i < count; i++)
        {
            ids[i] = profiles.GetArrayElementAtIndex(i).FindPropertyRelative("id").intValue;
            original[i] ??= JsonUtility.ToJson(source.Find(ids[i]));
        }
        preview = new HeroPortraitPreview();
        index = Mathf.Clamp(index, 0, count - 1);
        RefreshAll();
        preview.Select(draft.Find(ids[index]));
        lastUpdate = EditorApplication.timeSinceStartup;
        Undo.undoRedoPerformed += RefreshAll;
    }

    /// <summary>关闭或重新编译时停止监听并释放预览渲染资源。</summary>
    private void OnDisable()
    {
        Undo.undoRedoPerformed -= RefreshAll;
        preview?.Dispose();
        preview = null;
        editing?.Dispose();
        editing = null;
    }

    /// <summary>仅在窗口销毁时清除临时草稿。</summary>
    private void OnDestroy()
    {
        if (draft) DestroyImmediate(draft);
    }

    /// <summary>撤销和重做可能涉及未选中的武将，重新统计整份草稿。</summary>
    private void RefreshAll()
    {
        editing.Update();
        changed.Clear();
        for (int i = 0; i < ids.Length; i++) Track(i);
        RefreshCurrent();
    }

    /// <summary>按实际参数差异显示待保存标记，回到初值时自动清除。</summary>
    private void Track(int i)
    {
        var profile = draft.Find(ids[i]);
        bool dirty = JsonUtility.ToJson(profile) != original[i];
        if (dirty) changed.Add(i);
        else changed.Remove(i);
        names[i] = $"{ids[i]}    {profile.heroName}" + (dirty ? "  *" : "");
        hasUnsavedChanges = changed.Count != 0;
        saveChangesMessage = $"有 {changed.Count} 位武将的立绘动作尚未保存，是否写入游戏配置？";
    }

    /// <summary>同步当前武将的局部编辑选项和预览缓存。</summary>
    private void RefreshCurrent()
    {
        var current = draft.Find(ids[index]);
        parts = new string[5 + current.hair.Length];
        parts[0] = "头部";
        parts[1] = "腰带";
        parts[2] = "武器 / 持物";
        parts[3] = "副手";
        parts[4] = "披风 / 宽袖";
        for (int i = 0; i < current.hair.Length; i++) parts[5 + i] = $"发梢 / 冠翎 / 胡须  {i + 1}";
        part = Mathf.Clamp(part, 0, parts.Length - 1);
        preview.Bind(current);
        Repaint();
    }

    /// <summary>切换武将时保留其他草稿，重新播放当前模式。</summary>
    private void SelectHero(int next)
    {
        GUI.FocusControl(null);
        index = next;
        seconds = 0;
        preview.Select(draft.Find(ids[index]));
        RefreshCurrent();
    }

    /// <summary>仅将改动过的武将写回配置，发现同一武将被外部修改时保护已有数据。</summary>
    public override void SaveChanges()
    {
        using var target = new SerializedObject(source);
        var heroes = target.FindProperty("heroes");
        foreach (int i in changed)
        {
            if (i >= heroes.arraySize || heroes.GetArrayElementAtIndex(i).FindPropertyRelative("id").intValue != ids[i]
                || JsonUtility.ToJson(source.Find(ids[i])) != original[i])
            {
                EditorUtility.DisplayDialog("配置已变化", $"{names[i]} 的配置已被其他操作修改，请先还原该武将到已保存状态再调整。", "知道了");
                return;
            }
            target.CopyFromSerializedProperty(profiles.GetArrayElementAtIndex(i));
        }
        target.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssetIfDirty(source);
        if (EditorUtility.IsDirty(source))
        {
            ShowNotification(new GUIContent("写入失败，请检查配置文件是否可写"));
            return;
        }
        foreach (int i in changed) original[i] = JsonUtility.ToJson(source.Find(ids[i]));
        RefreshAll();
        base.SaveChanges();
    }

    /// <summary>只替换当前武将的草稿，支持撤销，保存前不会改动游戏配置。</summary>
    private void Restore(HeroPortraitSettings from)
    {
        int id = ids[index];
        string json = JsonUtility.ToJson(from.Find(id));
        if (from == source) original[index] = json;
        Undo.RegisterCompleteObjectUndo(draft, "还原武将立绘");
        JsonUtility.FromJsonOverwrite(json, draft.Find(id));
        RefreshAll();
    }

    /// <summary>不依赖运行模式，以游戏帧率限制预览刷新，暂停或对比时保持当前时间。</summary>
    private void Update()
    {
        if (preview == null) return;
        double now = EditorApplication.timeSinceStartup;
        double delta = now - lastUpdate;
        if (delta < 1d / Grid.Fps) return;
        lastUpdate = now;
        if (paused || comparing) return;
        seconds += Mathf.Min((float)delta, .1f);
        Repaint();
    }

    /// <summary>从零开始重播召唤动作或持续播放待机动画。</summary>
    private void Play(bool entrance)
    {
        summon = entrance;
        paused = false;
        seconds = 0;
        Repaint();
    }

    /// <summary>布局左侧预览、右侧参数及固定底部操作栏。</summary>
    private void OnGUI()
    {
        if (preview == null || !source)
        {
            EditorGUILayout.HelpBox("未找到有效的立绘配置，请检查 " + SettingsPath, MessageType.Warning);
            return;
        }
        editing.Update();
        float split = position.width - Mathf.Clamp(position.width * .42f, 366, 450);
        EditorGUI.DrawRect(new Rect(0, 0, split, position.height), new Color(.105f, .115f, .14f));
        GUILayout.BeginArea(new Rect(split + 12, 12, position.width - split - 24, position.height - 24));
        EditorGUILayout.BeginHorizontal();
        int next = EditorGUILayout.Popup(index, names, GUILayout.Height(22));
        if (GUILayout.Button("上一位", GUILayout.Width(55))) next = (index + ids.Length - 1) % ids.Length;
        if (GUILayout.Button("下一位", GUILayout.Width(55))) next = (index + 1) % ids.Length;
        EditorGUILayout.EndHorizontal();
        if (index != next) SelectHero(next);
        GUILayout.Space(8);
        scroll = EditorGUILayout.BeginScrollView(scroll);
        var hero = profiles.GetArrayElementAtIndex(index);
        foreach (string field in Movement) EditorGUILayout.PropertyField(hero.FindPropertyRelative(field));
        GUILayout.Space(12);
        EditorGUILayout.LabelField("局部控制", EditorStyles.boldLabel);
        int chosen = EditorGUILayout.Popup("调整区域", part, parts);
        if (chosen != part)
        {
            part = chosen;
            showPoints = true;
        }
        DrawFields(hero, out var handles, out var radius);
        GUILayout.Space(6);
        EditorGUILayout.HelpBox("勾选控制点后，在左侧拖动标记调整位置。坐标以原图左上角为起点，范围为 252 × 315。", MessageType.None);
        EditorGUILayout.EndScrollView();
        DrawActions();
        GUILayout.EndArea();

        DrawPreview(split, handles, radius);
        if (editing.ApplyModifiedProperties())
        {
            Track(index);
            RefreshCurrent();
        }
    }

    /// <summary>只显示被选中区域的锚点、半径和摆幅，复用配置字段的中文名称与数值限制。</summary>
    private void DrawFields(SerializedProperty hero, out SerializedProperty[] handles, out SerializedProperty radius)
    {
        SerializedProperty group = hero;
        string[] fields;
        string radiusName;
        switch (part)
        {
            case 0: fields = Head; radiusName = "faceRadius"; break;
            case 1: fields = Belt; radiusName = null; break;
            case 2: fields = Weapon; radiusName = "width"; break;
            case 3: fields = Hand; radiusName = "handRadius"; break;
            default:
                group = part == 4 ? hero.FindPropertyRelative("cape")
                    : hero.FindPropertyRelative("hair").GetArrayElementAtIndex(part - 5);
                fields = Flow;
                radiusName = "radius";
                break;
        }
        handles = new SerializedProperty[fields.Length];
        for (int i = 0; i < fields.Length; i++)
        {
            var point = handles[i] = group.FindPropertyRelative(fields[i]);
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(point);
            if (EditorGUI.EndChangeCheck())
            {
                Vector2 p = point.vector2Value;
                point.vector2Value = new Vector2(Mathf.Clamp(p.x, 0, Grid.SizeX), Mathf.Clamp(p.y, 0, Grid.SizeY));
            }
        }
        radius = radiusName == null ? null : group.FindPropertyRelative(radiusName);
        if (radius != null)
        {
            EditorGUI.BeginChangeCheck();
            EditorGUILayout.PropertyField(radius);
            if (EditorGUI.EndChangeCheck() && radius.propertyType == SerializedPropertyType.Vector2)
                radius.vector2Value = Vector2.Max(Vector2.one, radius.vector2Value);
        }
        if (part >= 4) EditorGUILayout.PropertyField(group.FindPropertyRelative("amplitude"));
    }

    /// <summary>还原按钮作用于单个武将，保存按钮明确显示本次写入的武将数。</summary>
    private void DrawActions()
    {
        GUILayout.Space(8);
        EditorGUILayout.BeginHorizontal();
        using (new EditorGUI.DisabledScope(!defaults || defaults.Find(ids[index]) == null))
            if (GUILayout.Button("本将恢复默认", GUILayout.Height(24))) Restore(defaults);
        if (GUILayout.Button("本将还原已存", GUILayout.Height(24))) Restore(source);
        EditorGUILayout.EndHorizontal();
        using (new EditorGUI.DisabledScope(!hasUnsavedChanges))
            if (GUILayout.Button(hasUnsavedChanges ? $"保存修改（{changed.Count} 位武将）" : "已同步游戏配置", GUILayout.Height(30)))
                SaveChanges();
    }

    /// <summary>提供召唤重播、待机、暂停、按住对比和辅助线开关。</summary>
    private void DrawPreview(float width, SerializedProperty[] handles, SerializedProperty radius)
    {
        GUILayout.BeginArea(new Rect(12, 12, width - 24, 28));
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("重播召唤", GUILayout.Height(24))) Play(true);
        if (GUILayout.Button("循环待机", GUILayout.Height(24))) Play(false);
        if (GUILayout.Button(paused ? "继续" : "暂停", GUILayout.Height(24))) paused = !paused;
        DrawCompareButton();
        GUILayout.EndHorizontal();
        GUILayout.EndArea();

        float scale = Mathf.Min((width - 32) / Grid.SizeX, (position.height - 94) / Grid.SizeY);
        Rect rect = new Rect(0, 0, Grid.SizeX * scale, Grid.SizeY * scale);
        rect.center = new Vector2(width * .5f, position.height * .5f);
        preview.Draw(rect, seconds, summon, comparing ? 0 : source.intensity,
            showGrid && !comparing, showPoints && !comparing ? handles : null, radius);

        GUILayout.BeginArea(new Rect(14, position.height - 34, width - 28, 28));
        GUILayout.BeginHorizontal();
        showPoints = GUILayout.Toggle(showPoints, "控制点");
        showGrid = GUILayout.Toggle(showGrid, "顶点网格");
        GUILayout.FlexibleSpace();
        string mode = comparing ? "原图" : paused ? "暂停" : summon ? "召唤 → 待机" : "循环待机";
        GUILayout.Label($"{mode}    {seconds:F2} 秒    强度 {source.intensity:0.##}", EditorStyles.whiteMiniLabel);
        GUILayout.EndHorizontal();
        GUILayout.EndArea();
    }

    /// <summary>按下时冻结时间并显示原图，即使移出按钮再松开也能返回刚才的动作帧。</summary>
    private void DrawCompareButton()
    {
        var label = new GUIContent("按住看原图");
        var style = GUI.skin.button;
        Rect button = GUILayoutUtility.GetRect(label, style, GUILayout.Height(24));
        int id = GUIUtility.GetControlID(FocusType.Passive, button);
        Event e = Event.current;
        if (e.type == EventType.MouseDown && e.button == 0 && button.Contains(e.mousePosition))
        {
            GUIUtility.hotControl = id;
            comparing = true;
            e.Use();
            Repaint();
        }
        else if (comparing && (e.rawType == EventType.MouseUp || e.type == EventType.Ignore || GUIUtility.hotControl != id))
        {
            if (GUIUtility.hotControl == id) GUIUtility.hotControl = 0;
            comparing = false;
            if (e.type == EventType.MouseUp) e.Use();
            Repaint();
        }
        if (e.type == EventType.Repaint)
            style.Draw(button, label, button.Contains(e.mousePosition), comparing, false, false);
    }
}
