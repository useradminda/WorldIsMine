using UnityEngine;

/// <summary>为可见的存活武将持续保存动画姿势，移动和原地动作都使用真实的历史姿势。</summary>
public sealed class HeroAfterimage
{
    private const float TeleportDistance = 6f;
    private static readonly int AnimMap = Shader.PropertyToID("_AnimMap");
    private static Material recentMaterial;
    private static Material olderMaterial;
    private static HeroAfterimageSettings settings;

    /// <summary>记录采样时的世界变换和动作帧，动作切换后旧剪影仍保持采样时的姿势。</summary>
    private struct Sample
    {
        public Matrix4x4 Matrix;
        public Texture Map;
        public float Frame;
        public float Time;
        public Vector3 Position;
        public bool Attacking;
    }

    private readonly ActionFlow flow;
    private readonly MeshRenderer renderer;
    private readonly Mesh mesh;
    private readonly Sample[] samples = new Sample[HeroAfterimageParameters.MaxCount];
    private HeroProgress progress;
    private Vector3 previousPosition;
    private int sampleCount;

    /// <summary>只在首次创建武将视图时取得本体网格和共享配置，不为单个武将复制材质。</summary>
    public HeroAfterimage(ActionFlow flow)
    {
        this.flow = flow;
        renderer = flow.GetComponent<MeshRenderer>();
        mesh = flow.GetComponent<MeshFilter>().sharedMesh;
        if (settings == null) settings = Resources.Load<HeroAfterimageSettings>("Effects/HeroAfterimageSettings");
        if (recentMaterial == null) recentMaterial = Resources.Load<Material>("Effects/HeroAfterimage");
        if (olderMaterial == null) olderMaterial = Resources.Load<Material>("Effects/HeroAfterimageFade");
    }

    /// <summary>出场时绑定本次玩家的培养记录，回收或复活时清除之前的姿势。</summary>
    public void Bind(HeroProgress hero)
    {
        progress = hero;
        ResetTrail();
    }

    /// <summary>释放历史动作贴图的引用，防止死亡、传送和视图复用后拖出旧残影。</summary>
    private void ResetTrail()
    {
        if (sampleCount == 0) return;
        System.Array.Clear(samples, 0, samples.Length);
        sampleCount = 0;
    }

    /// <summary>只要达到整星门槛且存活就持续留影。动作停顿时保留上一组姿势，不按时间清空。</summary>
    public void Draw(Vector3 position, bool dead)
    {
        if (progress == null || dead || !settings.TryGetTint(progress.Star, out var tint))
        {
            ResetTrail();
            return;
        }

        // 离开镜头时跳过绘制，重新可见时在当前位置重建，不连接镜头外的旧轨迹。
        if (!renderer.enabled || !renderer.isVisible)
        {
            ResetTrail();
            return;
        }

        Vector3 delta = position - previousPosition;
        delta.y = 0f;
        if (delta.sqrMagnitude > TeleportDistance * TeleportDistance)
            ResetTrail();
        previousPosition = position;

        HeroAfterimageParameters options = settings.Parameters;
        int limit = Mathf.Clamp(options.Count, 1, samples.Length);
        sampleCount = Mathf.Min(sampleCount, limit);
        ActionData action = flow.CurrentActionData;
        // 只有实际跑动才沿运动反方向补间距。普攻、技能和待机始终使用采样原位。
        bool moving = action != null && action.ActionType == EActionType.run &&
            sampleCount > 0 && delta.sqrMagnitude > 0.000001f;
        if (action != null && action.ActionType != EActionType.die)
        {
            bool attacking = action.ActionType == EActionType.attack || action.ActionType == EActionType.skill;
            // 起手时丢弃跑动阶段的旧位置，第一刀不会带出身后的整匹坐骑。
            if (attacking && sampleCount > 0 && !samples[0].Attacking)
                ResetTrail();
            float duration = attacking ? options.AttackLifetime : options.Lifetime;
            float now = Time.time;
            if (sampleCount == 0 || samples[0].Attacking != attacking || now - samples[0].Time >= duration / limit)
                Capture(action, attacking, now, limit);
        }

        Vector3 backward = moving ? -delta.normalized : Vector3.zero;
        for (int i = 0; i < sampleCount; i++)
            QueueSample(samples[i], i, tint, options, backward);
    }

    /// <summary>记录采样时的贴图、帧和朝向，复用定长数组，每次只替换最早的姿势。</summary>
    private void Capture(ActionData action, bool attacking, float now, int limit)
    {
        Material source = action.Mat;
        if (source == null || !source.HasProperty(AnimMap)) return;
        Texture map = source.GetTexture(AnimMap);
        if (map == null) return;

        sampleCount = Mathf.Min(sampleCount + 1, limit);
        for (int i = sampleCount - 1; i > 0; i--) samples[i] = samples[i - 1];
        samples[0] = new Sample
        {
            Matrix = renderer.localToWorldMatrix,
            Map = map,
            Frame = flow.GetCurrentPoseUV(),
            Time = now,
            Position = previousPosition,
            Attacking = attacking
        };
    }

    /// <summary>移动时优先保留真实路径，只补齐不足的间距。原地挥刀仅保留历史姿势。</summary>
    private void QueueSample(in Sample sample, int index, HeroAfterimageSettings.Tint tint, HeroAfterimageParameters options, Vector3 backward)
    {
        Matrix4x4 matrix = sample.Matrix;
        if (backward != Vector3.zero && !sample.Attacking)
        {
            float spacing = options.MoveOffset * (index + 1) / Mathf.Clamp(options.Count, 1, samples.Length);
            Vector3 travel = previousPosition - sample.Position;
            travel.y = 0f;
            float extra = Mathf.Max(0f, spacing - travel.magnitude);
            matrix.m03 += backward.x * extra;
            matrix.m23 += backward.z * extra;
        }

        float fraction = (float)index / Mathf.Max(1, sampleCount - 1);
        float opacity = Mathf.Lerp(1f, options.FarOpacity, fraction);
        Material material = index == 0 ? recentMaterial : olderMaterial;
        HeroAfterimageBatch.Add(mesh, sample.Map, material, renderer.gameObject.layer,
            matrix, new Vector4(1f / sample.Map.width, sample.Frame, opacity, (float)tint), settings);
    }
}
