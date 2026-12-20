using UnityEngine;

/// <summary>为一座城门维护独立的烧痕、裂纹和碎屑，随城门绑定和战斗清场复用。</summary>
internal sealed class DoorDamageEffect
{
    private const string DebrisPath = "Effects/V1_Fx_城门碎裂";
    private const float SpreadSeconds = 2.4f;
    private static readonly int CentersId = Shader.PropertyToID("_BurnCenters");
    private static readonly int StageId = Shader.PropertyToID("_DamageStage");
    private static readonly float[] Radii = { 0f, 2.3f, 3.35f, 4.45f };
    private static readonly float[] HitIntervals = { 0f, 1.2f, 0.8f, 0.5f };

    private readonly Vector4[] centers = new Vector4[6];
    private readonly float[] initialRadii = new float[6];
    private readonly System.Random random = new System.Random();
    private RenderComponent surface;
    private Material originalMaterial;
    private int count;
    private int stage;
    private float stageStart;
    private float nextHitTime;
    private float lastBurstTime;
    private bool spreading;
    private bool destroyed;
    private GameObject debris;
    private ParticleSystem grit, stone, tile, wood, dust;

    /// <summary>复用城门闪白组件的属性块，避免受击时覆盖已有裂纹。</summary>
    public void Bind(RenderComponent render)
    {
        surface = render;
        originalMaterial = render.Render.sharedMaterial;
        for (int i = 0; i < centers.Length; i++)
            centers[i] = new Vector4(0, 0, 0, -10f);
    }

    /// <summary>把实际着火位置转换为网格局部坐标，抖动时痕迹跟随建筑表面。</summary>
    public void AddFire(Vector3 position)
    {
        Vector3 local = surface.Render.transform.InverseTransformPoint(position);
        centers[count++] = new Vector4(local.x, local.y, local.z, -0.6f);
    }

    /// <summary>跨档立即碎裂，普通受击分档限频，归零时仅爆发一次。</summary>
    public void Tick(int newStage, bool hit, bool dead, float now)
    {
        if (newStage == 0)
            return;

        bool advanced = newStage > stage;
        if (advanced)
        {
            if (stage == 0)
                surface.Render.sharedMaterial = Resources.Load<Material>("Effects/DoorDamage");
            for (int i = 0; i < count; i++)
                initialRadii[i] = centers[i].w;
            stageStart = now;
            stage = newStage;
            spreading = true;
        }

        if (spreading)
            Spread(now);

        if (dead && !destroyed)
        {
            destroyed = true;
            // 最后一击覆盖前四个独立位置，避免重复挂点叠加过多粒子。
            for (int i = 0; i < 4; i++)
                Burst(i, 4, now);
        }
        else if (!destroyed && (advanced || (hit && now >= nextHitTime)))
        {
            int index = advanced ? count - 2 : random.Next(count);
            Burst(index, stage, now);
            if (advanced)
                Burst(index + 1, stage, now);
            nextHitTime = now + HitIntervals[stage];
        }

        // 最长寿命为 1.41 秒，停攻后归还整个发射器。
        if (debris != null && now - lastBurstTime > 1.5f)
            RecycleDebris();
    }

    /// <summary>各个火源从当前半径继续扩散，达到目标后停止更新材质参数。</summary>
    private void Spread(float now)
    {
        float t = Mathf.Clamp01((now - stageStart) / SpreadSeconds);
        float progress = 1f - (1f - t) * (1f - t);
        for (int i = 0; i < count; i++)
            centers[i].w = Mathf.Lerp(initialRadii[i], Radii[stage], progress);

        MaterialPropertyBlock block = surface.PropertyBlock;
        block.SetVectorArray(CentersId, centers);
        block.SetFloat(StageId, stage);
        surface.Render.SetPropertyBlock(block);
        spreading = t < 1f;
    }

    /// <summary>每座城门只租用一组世界空间发射器，连续命中时保留空中的旧碎片。</summary>
    private void Burst(int index, int strength, float now)
    {
        Vector3 origin = surface.Render.transform.TransformPoint(centers[index]) + Vector3.up * 0.32f;
        if (debris == null)
        {
            debris = UnitViewFactory.CreateGob(DebrisPath, origin, Vector3.forward);
            Transform root = debris.transform;
            grit = root.Find("Grit").GetComponent<ParticleSystem>();
            stone = root.Find("Stone").GetComponent<ParticleSystem>();
            tile = root.Find("Tile").GetComponent<ParticleSystem>();
            wood = root.Find("Wood").GetComponent<ParticleSystem>();
            dust = root.Find("Dust").GetComponent<ParticleSystem>();
            grit.Play();
            stone.Play();
            tile.Play();
            wood.Play();
            dust.Play();
        }

        lastBurstTime = now;
        // 挂点位于屋顶或石质走道，按网格高度区分两类掉落物。
        Bounds bounds = surface.Render.bounds;
        bool roof = origin.y > bounds.min.y + bounds.size.y * 0.64f;
        int amount = strength == 4 ? 6 : strength;
        Emit(grit, origin, 3 + amount * 2, 1.25f);
        Emit(stone, origin, roof ? amount - 1 : amount, 0.9f);
        if (roof && strength >= 2)
        {
            Emit(tile, origin, amount, 1.1f);
            Emit(wood, origin, amount / 2, 0.95f);
        }
        Emit(dust, origin, 1 + amount, 0.33f);
    }

    /// <summary>碎片向镜头一侧和两翼弹出，再由粒子重力和旋转模块控制下落。</summary>
    private void Emit(ParticleSystem layer, Vector3 origin, int number, float speed)
    {
        for (int i = 0; i < number; i++)
        {
            var particle = new ParticleSystem.EmitParams
            {
                position = origin + new Vector3(Range(-0.4f, 0.4f), 0f, Range(-0.45f, 0.45f)),
                velocity = new Vector3(Range(1.5f, 6.8f), Range(2.1f, 6.7f), Range(-7.6f, 7.6f)) * speed
            };
            layer.Emit(particle, 1);
        }
    }

    /// <summary>使用单独的表现随机数，避免影响战斗逻辑的随机序列。</summary>
    private float Range(float min, float max)
    {
        return Mathf.Lerp(min, max, (float)random.NextDouble());
    }

    /// <summary>停止所有发射层并清空世界空间粒子，防止复用时上一轮碎屑重新出现。</summary>
    private void RecycleDebris()
    {
        grit.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        stone.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        tile.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        wood.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        UnitViewFactory.RemoveGob(DebrisPath, debris);
        debris = null;
        grit = stone = tile = wood = dust = null;
    }

    /// <summary>回收飞散物，恢复原始共享材质并清空受损参数和本局计时。</summary>
    public void Clear()
    {
        if (debris != null)
            RecycleDebris();

        System.Array.Clear(centers, 0, centers.Length);
        if (surface != null)
        {
            if (surface.TryGetComponent(out SlashComponent slash))
                slash.ExitSlash();
            if (surface.Render.TryGetComponent(out ShakeComponent shake))
                shake.ResetShake();
        }

        if (surface != null && stage > 0)
        {
            surface.Render.sharedMaterial = originalMaterial;
            MaterialPropertyBlock block = surface.PropertyBlock;
            block.SetVectorArray(CentersId, centers);
            block.SetFloat(StageId, 0f);
            surface.Render.SetPropertyBlock(block);
        }

        originalMaterial = null;
        surface = null;
        stage = count = 0;
        nextHitTime = lastBurstTime = stageStart = 0f;
        spreading = destroyed = false;
    }
}
