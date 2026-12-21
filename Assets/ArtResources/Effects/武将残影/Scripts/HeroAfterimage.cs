using UnityEngine;

/// <summary>借用本体网格和动画贴图，绘制三星、四星黑色残影和五星起的金色残影。</summary>
public sealed class HeroAfterimage
{
    private const int UnlockStar = 3;
    private const int GoldStar = 5;
    private const float Interval = 0.12f;
    private const float Lifetime = Interval * 2f;
    private const float TeleportDistance = 6f;
    private static readonly int AnimMap = Shader.PropertyToID("_AnimMap");
    private static Material recentMaterial;
    private static Material olderMaterial;

    /// <summary>记录采样时的世界变换和动画帧，切换动作后旧剪影仍保持原姿势。</summary>
    private struct Sample
    {
        public Matrix4x4 Matrix;
        public Texture Map;
        public float Frame;
        public float Time;
    }

    private readonly ActionFlow flow;
    private readonly MeshRenderer renderer;
    private readonly Mesh mesh;
    private HeroProgress progress;
    private Vector3 previousPosition;
    private bool tracking;
    private Sample recent;
    private Sample older;

    /// <summary>只在武将视图首次使用时缓存动作节点上的渲染组件。</summary>
    public HeroAfterimage(ActionFlow flow)
    {
        this.flow = flow;
        renderer = flow.GetComponent<MeshRenderer>();
        mesh = flow.GetComponent<MeshFilter>().sharedMesh;
    }

    /// <summary>出场时绑定玩家的长期成长记录，回收时传入空记录并释放旧姿势。</summary>
    public void Bind(HeroProgress hero)
    {
        progress = hero;
        ResetTrail();
    }

    /// <summary>清空采样，避免复活、传送或更换玩家时残留旧姿势。</summary>
    private void ResetTrail()
    {
        recent = default;
        older = default;
        tracking = false;
    }

    /// <summary>仅在可见的武将移动时采样，停下后继续绘制剩余的淡出帧。</summary>
    public void Draw(Vector3 position, bool dead)
    {
        if (progress == null || progress.Star < UnlockStar || dead || !renderer.isVisible || !renderer.enabled)
        {
            if (tracking) ResetTrail();
            return;
        }
        if (!tracking)
        {
            tracking = true;
            previousPosition = position;
            return;
        }

        Vector3 delta = position - previousPosition;
        previousPosition = position;
        float distanceSq = delta.x * delta.x + delta.z * delta.z;
        if (distanceSq > TeleportDistance * TeleportDistance)
        {
            ResetTrail();
            return;
        }

        float now = Time.time;
        if (distanceSq > 0.0001f && (recent.Map == null || now - recent.Time >= Interval))
            Capture(now);

        if (recent.Map == null) return;
        if (now - recent.Time >= Lifetime)
        {
            ResetTrail();
            return;
        }
        QueueSample(older, olderMaterial, now);
        QueueSample(recent, recentMaterial, now);
    }

    /// <summary>从当前动作读取动画贴图，只保留最近两次采样，不复制模型或烘焙网格。</summary>
    private void Capture(float now)
    {
        Material source = flow.CurrentActionData?.Mat;
        if (source == null || !source.HasProperty(AnimMap)) return;
        Texture map = source.GetTexture(AnimMap);
        if (map == null) return;

        if (recentMaterial == null)
            recentMaterial = Resources.Load<Material>("Effects/HeroAfterimage");
        if (olderMaterial == null)
            olderMaterial = Resources.Load<Material>("Effects/HeroAfterimageFade");
        older = recent;
        recent = new Sample
        {
            Matrix = renderer.localToWorldMatrix,
            Map = map,
            Frame = flow.GetCurrentPoseUV(),
            Time = now
        };
    }

    /// <summary>用采样参数的第四分量传递当前星级对应的颜色档位，同批武将可独立换色。</summary>
    private void QueueSample(in Sample sample, Material material, float now)
    {
        float age = now - sample.Time;
        if (sample.Map == null || age >= Lifetime) return;
        float fade = 1f - age / Lifetime;
        float gold = progress.Star >= GoldStar ? 1f : 0f;
        HeroAfterimageBatch.Add(mesh, sample.Map, material, renderer.gameObject.layer,
            sample.Matrix, new Vector4(1f / sample.Map.width, sample.Frame, fade, gold));
    }
}
