using UnityEngine;
using UnityEngine.UI;

/// <summary>在原有征召和信息页图片上直接移动网格顶点，保留原图比例、透明通道、溶解材质和遮罩。</summary>
[RequireComponent(typeof(Image))]
[DisallowMultipleComponent]
public sealed class HeroPortraitMotion : BaseMeshEffect
{
    [SerializeField] private Image portrait;
    [SerializeField] private HeroPortraitSettings settings;

    private const int Columns = 24, Rows = 30, FrameRate = 30;
    private const float Width = 252f, Height = 315f, EntranceDuration = 1.05f;
    // 两份运行时缓存必须配套，避免编辑器重载脚本后只恢复动作配置。
    [System.NonSerialized] private HeroPortraitSettings.Profile profile;
    [System.NonSerialized] private Region[] regions;
    private int heroId, revision, frame;
    private bool summon;
    private float startTime;

    /// <summary>加载原始精灵并选择本次出场的区域参数，缺少配置时保留静态图片。</summary>
    public void Show(SoliderCfg hero, bool playSummon)
    {
        portrait.sprite = LoadPortrait(hero);
        portrait.enabled = portrait.sprite != null;
        summon = playSummon;
        if (heroId != hero.id || (settings != null && revision != settings.Revision))
        {
            heroId = hero.id;
            PrepareRegions();
        }
        Restart();
    }

    /// <summary>按单位表里的大图路径读取原始精灵，兼容旧预制体。</summary>
    public static Sprite LoadPortrait(SoliderCfg hero)
    {
        if (string.IsNullOrWhiteSpace(hero.bigImg)) return null;
        string path = hero.bigImg.Replace('\\', '/').Trim();
        if (path.EndsWith(".png", System.StringComparison.OrdinalIgnoreCase))
            path = path.Substring(0, path.Length - 4);
        return Resources.Load<Sprite>(path);
    }

    /// <summary>队列复用节点时重新对齐立绘动作和出场动画。</summary>
    protected override void OnEnable()
    {
        base.OnEnable();
        if (!Application.IsPlaying(gameObject) || heroId == 0) return;
        if (regions == null) PrepareRegions();
        if (profile != null) Restart();
    }

    /// <summary>从当前时刻开始播放，确保同一位英雄连续出场也能重新亮相。</summary>
    private void Restart()
    {
        startTime = Time.unscaledTime;
        frame = 0;
        portrait.SetVerticesDirty();
    }

    /// <summary>仅在切换武将或调整参数时计算顶点作用范围，重复展示时复用数组。</summary>
    private void PrepareRegions()
    {
        revision = settings != null ? settings.Revision : 0;
        profile = settings != null && settings.intensity > 0 ? settings.Find(heroId) : null;
        if (profile == null) return;
        regions ??= new Region[(Rows + 1) * (Columns + 1)];
        FillRegions(regions, profile);
    }

    /// <summary>按立绘的设计坐标预计算每个顶点的作用范围，供游戏和编辑器共用。</summary>
    private static void FillRegions(Region[] regions, HeroPortraitSettings.Profile profile)
    {
        for (int j = 0, k = 0; j <= Rows; j++)
            for (int i = 0; i <= Columns; i++)
                regions[k++] = new Region(new Vector2(i * Width / Columns, j * Height / Rows), profile);
    }

    /// <summary>可见时以独立于战斗倍速的时间刷新，检查器参数变更后同步更新作用范围。</summary>
    private void Update()
    {
        if (!Application.IsPlaying(gameObject) || !portrait.enabled || portrait.sprite == null) return;
        if (settings != null && settings.Revision != revision)
        {
            PrepareRegions();
            portrait.SetVerticesDirty();
        }
        if (profile == null || portrait.canvasRenderer.cull) return;
        int next = (int)((Time.unscaledTime - startTime) * FrameRate);
        if (frame == next) return;
        frame = next;
        portrait.SetVerticesDirty();
    }

    /// <summary>根据当前时间直接计算立绘顶点偏移，在四角原始坐标范围内换算显示尺寸和纹理坐标。</summary>
    public override void ModifyMesh(VertexHelper mesh)
    {
        // 编辑模式和预制体舞台保留原始四边形，独立立绘预览由 PreviewGrid 驱动。
        if (!Application.IsPlaying(gameObject) || !IsActive() || profile == null || regions == null) return;
        if (settings == null || portrait.sprite == null || mesh.currentVertCount != 4) return;
        BuildMesh(mesh, profile, regions, frame, summon, settings.intensity);
    }

    /// <summary>将原始图片四边形展开为当前帧的变形网格，预览与游戏走同一套计算。</summary>
    private static void BuildMesh(VertexHelper mesh, HeroPortraitSettings.Profile profile, Region[] regions,
        int frame, bool summon, float intensity)
    {
        UIVertex bottom = default, top = default;
        mesh.PopulateUIVertex(ref bottom, 0);
        mesh.PopulateUIVertex(ref top, 2);
        Vector3 span = top.position - bottom.position;
        Vector4 uvSpan = top.uv0 - bottom.uv0;
        Motion motion = new Motion(profile, frame / (float)FrameRate, summon);
        mesh.Clear();
        const int stride = Columns + 1;
        for (int j = 0, k = 0; j <= Rows; j++)
        {
            float y = j / (float)Rows;
            for (int i = 0; i <= Columns; i++, k++)
            {
                float x = i / (float)Columns;
                Vector2 offset = regions[k].Offset(in motion) * intensity;
                UIVertex v = bottom;
                v.position.x = bottom.position.x + (x + offset.x / Width) * span.x;
                v.position.y = top.position.y - (y + offset.y / Height) * span.y;
                v.uv0.x = bottom.uv0.x + x * uvSpan.x;
                v.uv0.y = top.uv0.y - y * uvSpan.y;
                mesh.AddVert(v);
                if (i == 0 || j == 0) continue;
                mesh.AddTriangle(k - stride - 1, k - stride, k);
                mesh.AddTriangle(k - stride - 1, k, k - 1);
            }
        }
    }

#if UNITY_EDITOR
    /// <summary>仅在编辑器中提供独立的预览网格，不需要场景、画布或运行中的游戏对象。</summary>
    public sealed class PreviewGrid : System.IDisposable
    {
        public const int Stride = Columns + 1, Fps = FrameRate;
        public const float SizeX = Width, SizeY = Height;
        private readonly Region[] samples = new Region[(Rows + 1) * Stride];
        private readonly VertexHelper vertices = new VertexHelper();
        private HeroPortraitSettings.Profile current;

        /// <summary>在切换武将或调整草稿时更新作用范围。</summary>
        public void Bind(HeroPortraitSettings.Profile value)
        {
            current = value;
            FillRegions(samples, current);
        }

        /// <summary>用完整纹理坐标生成预览，强度为零时显示未变形的原图。</summary>
        public void Evaluate(Mesh target, float seconds, bool playSummon, float intensity)
        {
            vertices.Clear();
            vertices.AddVert(Vector3.zero, Color.white, Vector2.zero);
            vertices.AddVert(new Vector3(0, Height), Color.white, Vector2.up);
            vertices.AddVert(new Vector3(Width, Height), Color.white, Vector2.one);
            vertices.AddVert(new Vector3(Width, 0), Color.white, Vector2.right);
            BuildMesh(vertices, current, samples, (int)(seconds * FrameRate), playSummon, intensity);
            vertices.FillMesh(target);
        }

        /// <summary>关窗时归还顶点缓存。</summary>
        public void Dispose() => vertices.Dispose();
    }
#endif

    /// <summary>本帧共用的呼吸、风和亮相节奏，每次刷新只计算一次三角函数。</summary>
    private readonly struct Motion
    {
        public readonly float side, lift, expand, nod, swing, hand, windSin, windCos;

        /// <summary>吸气时胸甲轻抬，头部和持物延迟跟随。出场冲量平滑衰减，待机始终连续。</summary>
        public Motion(HeroPortraitSettings.Profile p, float seconds, bool playSummon)
        {
            float phase = seconds * (2f * Mathf.PI / p.period);
            float wind = seconds * (2f * Mathf.PI / p.windPeriod);
            float u = playSummon ? Mathf.Clamp01(seconds / EntranceDuration) : 1f;
            float impulse = p.entrance * (1f - u) * (1f - u) * -Mathf.Cos(u * 8f);
            float gust = 1f + p.entrance * 3f * u * (1f - u) * (1f - u);
            float breath = Mathf.Sin(phase);
            side = p.sway * (Mathf.Sin(phase - .55f) + impulse);
            lift = -p.lift * (breath + 1.65f * impulse);
            expand = p.lift * (.42f * breath + .6f * impulse);
            nod = p.nod * Mathf.Deg2Rad * (Mathf.Sin(phase - .75f) - 1.25f * impulse);
            swing = p.swing * Mathf.Deg2Rad * (Mathf.Sin(phase - 1.12f) + 1.3f * impulse);
            hand = p.lift * (.35f * Mathf.Sin(phase - .85f) - .42f * impulse);
            windSin = gust * Mathf.Sin(wind);
            windCos = gust * Mathf.Cos(wind);
        }
    }

    /// <summary>一个顶点在躯干、脸、武器与衣料区域内的影响量，坐标使用立绘设计尺寸。</summary>
    private readonly struct Region
    {
        private readonly float body, rise, chest, palm;
        private readonly Vector2 headArc, toolArc, sinOffset, cosOffset;

        /// <summary>用柔和边界区分刚性区域与随风区域，腰带以下逐步固定，避免底边移动。</summary>
        public Region(Vector2 point, HeroPortraitSettings.Profile p)
        {
            float anchor = Mathf.SmoothStep(0f, 1f, (Height - point.y) / 42f);
            // 眼、鼻、嘴所在的中心区同向移动，避免附近的发梢和扇面拉动五官。
            float face = 1f - Mathf.SmoothStep(0f, 1f, (RelativeRadius(point - p.face, p.faceRadius) - .95f) / .9f);
            float grip = Soft(Mathf.Min(Distance(point, p.grip, p.tip), Distance(point, p.grip, p.tail))
                / Mathf.Max(p.width, 1f)) * (1f - face);
            float hand = Soft(RelativeRadius(point - p.hand, p.handRadius)) * (1f - grip) * (1f - face);
            float free = (1f - face) * (1f - grip) * (1f - hand);
            float torso = Mathf.SmoothStep(0f, 1f, (p.belt.y + 17f - point.y) / 110f);
            // 枪杆横向摆动延续到画框外，纵向逐渐收住，保持底部切边平整。
            body = Mathf.Lerp(torso, .82f, grip);
            rise = body * Mathf.SmoothStep(0f, 1f, (Height - point.y) / 92f);
            chest = Mathf.Clamp((point.x - p.belt.x) / 84f, -1f, 1f) * free * torso * anchor;
            palm = hand * anchor;
            Vector2 neck = p.face + Vector2.up * p.faceRadius.y;
            headArc = new Vector2(neck.y - point.y, point.x - neck.x) * (face * anchor);
            toolArc = new Vector2(p.grip.y - point.y, (point.x - p.grip.x) * anchor) * grip;

            Vector2 sin = default, cos = default;
            foreach (var hair in p.hair) AddWave(point, hair, 0f, ref sin, ref cos);
            AddWave(point, p.cape, 1.18f, ref sin, ref cos);
            sinOffset = sin * (free * anchor);
            cosOffset = cos * (free * anchor);
        }

        /// <summary>将各个区域的位移叠加到当前顶点，保持面部和握持物的局部比例。</summary>
        public Vector2 Offset(in Motion m)
        {
            Vector2 delta = new Vector2(body * m.side + chest * m.expand, rise * m.lift + palm * m.hand);
            return delta + headArc * m.nod + toolArc * m.swing + sinOffset * m.windSin + cosOffset * m.windCos;
        }

        /// <summary>根据到区域中心的相对距离计算柔和过渡。</summary>
        private static float Soft(float d) => Mathf.SmoothStep(1f, 0f, (d - .6f) / 1.08f);

        /// <summary>计算相对于脸部或手部椭圆半径的距离。</summary>
        private static float RelativeRadius(Vector2 delta, Vector2 radii)
        {
            delta.x /= Mathf.Max(1f, radii.x);
            delta.y /= Mathf.Max(1f, radii.y);
            return delta.magnitude;
        }

        /// <summary>求到有限线段的距离，防止武器的影响延伸到身体其他部分。</summary>
        private static float Distance(Vector2 point, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a;
            float t = Mathf.Clamp01(Vector2.Dot(point - a, ab) / Mathf.Max(.001f, ab.sqrMagnitude));
            return (point - a - ab * t).magnitude;
        }

        /// <summary>沿发梢和衣摆方向传递波动，根部固定，末端的位移较大且有延迟。</summary>
        private static void AddWave(Vector2 point, HeroPortraitSettings.Flow flow, float delay,
            ref Vector2 sin, ref Vector2 cos)
        {
            float d = Mathf.Min(Distance(point, flow.start, flow.bend), Distance(point, flow.bend, flow.end));
            float coverage = Soft(d / Mathf.Max(1f, flow.radius));
            if (coverage <= 0f) return;
            Vector2 along = flow.end - flow.start;
            float t = Mathf.Clamp01(Vector2.Dot(point - flow.start, along) / Mathf.Max(.001f, along.sqrMagnitude));
            float lag = delay + 2.25f * t;
            Vector2 across = new Vector2(-along.y, along.x).normalized * (coverage * t * flow.amplitude);
            sin += across * Mathf.Cos(lag);
            cos -= across * Mathf.Sin(lag);
        }
    }
}
