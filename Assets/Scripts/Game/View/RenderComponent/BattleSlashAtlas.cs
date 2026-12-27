using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>保存武器攻击特效的共享材质及离线采样参数，供战斗中的瞬时刀光、反击和突刺使用。</summary>
public sealed class BattleSlashAtlas : ScriptableObject
{
    /// <summary>一组方向动画在图集中的位置、相对攻击者的中心和原始尺寸。</summary>
    [Serializable]
    public struct Clip
    {
        public string path;
        public int tile;
        public float width;
        public float height;
        public float forward;
        public float duration;
    }

    public Material material;
    public Clip[] clips;
}

/// <summary>将攻击时的世界坐标与姿态记录一次，按帧集中提交，不生成粒子物体或跟随攻击者。</summary>
public static class BattleSlashBatch
{
    /// <summary>单次挥击在释放瞬间的矩阵和播放参数，生命周期结束后直接从队列移除。</summary>
    private struct Strike
    {
        public Matrix4x4 matrix;
        public Vector4 playback;
        public double end;
    }

    private const int Capacity = 511;
    private static readonly int TimeId = Shader.PropertyToID("_BattleTime");
    private static readonly int PlaybackId = Shader.PropertyToID("_Playback");
    private static readonly Dictionary<string, BattleSlashAtlas.Clip> Clips = new Dictionary<string, BattleSlashAtlas.Clip>();
    private static readonly List<Strike> Active = new List<Strike>(512);
    private static readonly Matrix4x4[] Matrices = new Matrix4x4[Capacity];
    private static readonly Vector4[] Parameters = new Vector4[Capacity];
    private static Mesh quad;
    private static Material material;
    private static MaterialPropertyBlock properties;
    private static bool initialized;

    /// <summary>开局预加载一次图集。材质或设备不支持实例化时保留原有特效路径。</summary>
    public static void Initialize()
    {
        if (initialized) return;
        initialized = true;
        if (!SystemInfo.supportsInstancing || SystemInfo.maxTextureSize < 4096) return;
        BattleSlashAtlas atlas = Resources.Load<BattleSlashAtlas>("Effects/BattleSlash/Atlas");
        if (!atlas || !atlas.material || !atlas.material.enableInstancing || !atlas.material.shader.isSupported
            || !atlas.material.mainTexture) return;

        quad = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
        if (!quad) return;
        material = atlas.material;
        properties = new MaterialPropertyBlock();
        foreach (var clip in atlas.clips)
            Clips.Add(clip.path, clip);
    }

    /// <summary>只接管图集中已有的路径，保留释放朝向和反击范围缩放，其他特效继续由对象池处理。</summary>
    public static bool TryPlay(string path, Vector3 position, Quaternion rotation, float scale)
    {
        if (!Clips.TryGetValue(path, out var clip)) return false;

        Vector3 center = position + rotation * new Vector3(0f, clip.height, clip.forward) * scale;
        Active.Add(new Strike
        {
            matrix = Matrix4x4.TRS(center, rotation, Vector3.one * (clip.width * scale)),
            playback = new Vector4(clip.tile, Time.timeSinceLevelLoad, 1f / clip.duration, 0f),
            end = Time.timeAsDouble + clip.duration
        });
        return true;
    }

    /// <summary>逐帧压紧有效队列并按共享材质分批提交，保持同一批次内的出招顺序。</summary>
    public static void Flush()
    {
        if (Active.Count == 0) return;
        double now = Time.timeAsDouble;
        int alive = 0, count = 0;
        for (int i = 0; i < Active.Count; ++i)
        {
            Strike strike = Active[i];
            if (strike.end <= now) continue;
            if (alive != i) Active[alive] = strike;
            ++alive;
            Matrices[count] = strike.matrix;
            Parameters[count] = strike.playback;
            if (++count == Capacity)
            {
                Submit(count);
                count = 0;
            }
        }
        if (count != 0) Submit(count);
        if (alive < Active.Count) Active.RemoveRange(alive, Active.Count - alive);
    }

    /// <summary>一次提交多种刀光，由顶点着色器根据相机方向和释放时间选择动画。</summary>
    private static void Submit(int count)
    {
        properties.SetFloat(TimeId, Time.timeSinceLevelLoad);
        properties.SetVectorArray(PlaybackId, Parameters);
        Graphics.DrawMeshInstanced(quad, 0, material, Matrices, count, properties,
            ShadowCastingMode.Off, false, 0, null, LightProbeUsage.Off);
    }

    /// <summary>重开时清空未播完的刀光，不重新加载共享资源。</summary>
    public static void Clear()
    {
        Active.Clear();
    }

    /// <summary>战斗视图销毁时清除跨场景静态引用。</summary>
    public static void Release()
    {
        Clear();
        Clips.Clear();
        quad = null;
        material = null;
        properties = null;
        initialized = false;
    }
}
