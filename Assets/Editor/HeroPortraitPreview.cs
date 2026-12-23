using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using Grid = HeroPortraitMotion.PreviewGrid;

/// <summary>在独立预览场景显示立绘网格，把拖动的屏幕距离换算到立绘设计坐标。</summary>
internal sealed class HeroPortraitPreview : IDisposable
{
    private readonly Grid grid = new Grid();
    private readonly PreviewRenderUtility preview = new PreviewRenderUtility();
    private readonly Mesh mesh = new Mesh { name = "立绘预览", hideFlags = HideFlags.HideAndDontSave };
    private readonly Material material = new Material(Shader.Find("Sprites/Default")) { hideFlags = HideFlags.HideAndDontSave };
    private readonly List<Vector3> points = new List<Vector3>();
    private readonly Vector3[] ellipse = new Vector3[49];
    private readonly Vector3[] line = new Vector3[3];
    private readonly Color accent = new Color(.24f, .94f, 1f);
    private Vector2 dragStart, valueStart;
    private Rect area;

    /// <summary>设置正交镜头，使用和游戏相同的立绘画幅。</summary>
    public HeroPortraitPreview()
    {
        Camera camera = preview.camera;
        camera.orthographic = true;
        camera.orthographicSize = Grid.SizeY / 2;
        camera.transform.position = new Vector3(Grid.SizeX / 2, Grid.SizeY / 2, -10);
        camera.clearFlags = CameraClearFlags.SolidColor;
        camera.backgroundColor = new Color(.16f, .18f, .22f, 1);
        camera.nearClipPlane = .1f;
        camera.farClipPlane = 20;
        camera.allowHDR = false;
        mesh.MarkDynamic();
    }

    /// <summary>切换英雄时只加载所选原图，不改变原图导入设置。</summary>
    public void Select(HeroPortraitSettings.Profile profile)
    {
        material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>($"Assets/Resources/UIImgs/HeroSkill/{profile.id}.png");
        points.Clear();
        Bind(profile);
    }

    /// <summary>参数变化后重新计算作用范围。</summary>
    public void Bind(HeroPortraitSettings.Profile profile) => grid.Bind(profile);

    /// <summary>仅在重绘事件中渲染网格，鼠标事件沿用上次绘制的坐标。</summary>
    public void Draw(Rect rect, float time, bool summon, float intensity, bool showGrid, SerializedProperty[] handles,
        SerializedProperty radius)
    {
        if (material.mainTexture == null)
        {
            GUI.Label(rect, "未找到对应武将立绘", EditorStyles.centeredGreyMiniLabel);
            return;
        }
        area = rect;
        if (Event.current.type == EventType.Repaint)
        {
            grid.Evaluate(mesh, time, summon, intensity);
            mesh.GetVertices(points);
            preview.BeginPreview(rect, GUIStyle.none);
            preview.DrawMesh(mesh, Matrix4x4.identity, material, 0);
            preview.Render();
            preview.EndAndDrawPreview(rect);
        }
        if (points.Count == 0) return;
        Color oldColor = Handles.color;
        Handles.BeginGUI();
        if (showGrid && Event.current.type == EventType.Repaint) DrawGrid();
        if (handles != null) DrawHandles(handles, radius);
        Handles.EndGUI();
        Handles.color = oldColor;
    }

    /// <summary>将顶点从向上的网格坐标映射到向下的编辑器坐标。</summary>
    private Vector2 ScreenPoint(Vector3 p) =>
        new Vector2(area.x + p.x * area.width / Grid.SizeX, area.yMax - p.y * area.height / Grid.SizeY);

    /// <summary>绘制当前帧实际变形后的横纵网格。</summary>
    private void DrawGrid()
    {
        Handles.color = new Color(.5f, .95f, 1, .38f);
        for (int i = 0; i < points.Count; i++)
        {
            Vector2 p = ScreenPoint(points[i]);
            if (i % Grid.Stride != 0) Handles.DrawLine(p, ScreenPoint(points[i - 1]));
            if (i >= Grid.Stride) Handles.DrawLine(p, ScreenPoint(points[i - Grid.Stride]));
        }
    }

    /// <summary>按网格三角形插值得到原图控制点的当前显示位置，避免播放时标记漂离人物。</summary>
    private Vector2 Project(Vector2 value)
    {
        int columns = Grid.Stride - 1, rows = points.Count / Grid.Stride - 1;
        float x = value.x / Grid.SizeX * columns, y = value.y / Grid.SizeY * rows;
        int i = Mathf.Clamp((int)x, 0, columns - 1), j = Mathf.Clamp((int)y, 0, rows - 1);
        int k = j * Grid.Stride + i;
        x -= i;
        y -= j;
        Vector3 corner = points[k + (x > y ? 1 : Grid.Stride)];
        return ScreenPoint(points[k] * (1 - Mathf.Max(x, y)) + corner * Mathf.Abs(x - y)
            + points[k + Grid.Stride + 1] * Mathf.Min(x, y));
    }

    /// <summary>标出脸部及副手的椭圆，或沿武器和衣料路径连接三个可拖动锚点。</summary>
    private void DrawHandles(SerializedProperty[] handles, SerializedProperty radius)
    {
        for (int i = 0; i < handles.Length; i++)
            line[i] = Project(handles[i].vector2Value);
        if (Event.current.type == EventType.Repaint)
        {
            Handles.color = accent;
            if (handles.Length == 3) Handles.DrawAAPolyLine(2f, line);
            if (radius != null)
            {
                Vector2 r = radius.propertyType == SerializedPropertyType.Vector2
                    ? radius.vector2Value : Vector2.one * radius.floatValue;
                Vector2 center = handles[handles.Length / 2].vector2Value;
                for (int i = 0; i < ellipse.Length; i++)
                {
                    float t = i * Mathf.PI * 2 / (ellipse.Length - 1);
                    ellipse[i] = Project(center + new Vector2(Mathf.Cos(t) * r.x, Mathf.Sin(t) * r.y));
                }
                Handles.color = new Color(.4f, 1, 1, .65f);
                Handles.DrawAAPolyLine(1.5f, ellipse);
            }
        }
        for (int i = 0; i < handles.Length; i++) DragPoint(handles[i], line[i]);
    }

    /// <summary>捕获一个锚点的整次拖动，使用起始坐标计算增量，防止逐帧误差累积。</summary>
    private void DragPoint(SerializedProperty property, Vector2 p)
    {
        int id = GUIUtility.GetControlID(FocusType.Passive);
        Rect hit = new Rect(p.x - 9, p.y - 9, 18, 18);
        EditorGUIUtility.AddCursorRect(hit, MouseCursor.MoveArrow);
        Event e = Event.current;
        switch (e.GetTypeForControl(id))
        {
            case EventType.MouseDown when e.button == 0 && hit.Contains(e.mousePosition):
                GUIUtility.hotControl = id;
                GUI.FocusControl(null);
                dragStart = e.mousePosition;
                valueStart = property.vector2Value;
                e.Use();
                break;
            case EventType.MouseDrag when GUIUtility.hotControl == id:
                Vector2 next = valueStart + (e.mousePosition - dragStart) * (Grid.SizeX / area.width);
                property.vector2Value = new Vector2(Mathf.Clamp(next.x, 0, Grid.SizeX), Mathf.Clamp(next.y, 0, Grid.SizeY));
                GUI.changed = true;
                e.Use();
                break;
            case EventType.MouseUp when GUIUtility.hotControl == id:
                GUIUtility.hotControl = 0;
                e.Use();
                break;
            case EventType.Repaint:
                Handles.color = Color.black;
                Handles.DrawSolidDisc(p, Vector3.forward, 7);
                Handles.color = GUIUtility.hotControl == id ? Color.yellow : accent;
                Handles.DrawSolidDisc(p, Vector3.forward, 5);
                Rect label = new Rect(p.x + (p.x > area.xMax - 72 ? -70 : 10), p.y - 10, 60, 20);
                EditorGUI.DrawRect(label, new Color(0, 0, 0, .7f));
                GUI.Label(label, property.displayName, EditorStyles.whiteMiniLabel);
                break;
        }
    }

    /// <summary>释放临时预览场景、材质、网格和顶点数据。</summary>
    public void Dispose()
    {
        preview.Cleanup();
        grid.Dispose();
        UnityEngine.Object.DestroyImmediate(material);
        UnityEngine.Object.DestroyImmediate(mesh);
    }
}
