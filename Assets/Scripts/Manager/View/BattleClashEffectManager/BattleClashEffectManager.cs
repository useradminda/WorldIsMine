using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using ZTools;

/// <summary>战斗场景中随机受击特效的触发与回收配置。</summary>
[Serializable]
public class BattleClashEffectSettings
{
    public GameObject Prefab;
    [Range(1, 300)] public int MaxCount = 10;
    [Range(0f, 1f)] public float SpawnChance = 0.1f;
    [FormerlySerializedAs("ContactLifetime")]
    [Min(0.1f)] public float EffectLifetime = 3f;
    public float HeightOffset = 0.5f;
}

/// <summary>复用受击粒子，按战斗时间控制活跃数量和重开清场。</summary>
public class BattleClashEffectManager : Singleton<BattleClashEffectManager>, IManager
{
    /// <summary>保存一个池对象及其网格回放或旧粒子组件。</summary>
    private class EffectSlot
    {
        public GameObject Object;
        public ParticleSystem[] Particles;
        public float RemainingTime;
        public MeshRenderer Replay;
        public float ReplayTime;
    }

    private readonly List<EffectSlot> activeSlots = new List<EffectSlot>(100);
    private readonly Stack<EffectSlot> freeSlots = new Stack<EffectSlot>(100);
    private static readonly int HitLaunch = Shader.PropertyToID("_HitLaunch");
    private const float ReplayDuration = 0.65f;
    private MaterialPropertyBlock replayProperties;
    private float replayPhase;
    private BattleClashEffectSettings settings;
    private Transform root;

    /// <summary>设置本局战斗使用的受击配置。</summary>
    public void SetSettings(BattleClashEffectSettings config)
    {
        settings = config;
    }

    /// <summary>在未激活的根节点下预热实例，缓存粒子层级。</summary>
    public void ManagerInit()
    {
        ManagerDestroy();
        if (settings == null || settings.Prefab == null)
        {
            return;
        }
        root = new GameObject("BattleClashEffects").transform;
        root.gameObject.SetActive(false);
        int count = Mathf.Clamp(settings.MaxCount, 1, 300);
        activeSlots.Capacity = Mathf.Max(activeSlots.Capacity, count);
        for (int i = 0; i < count; i++)
        {
            GameObject instance = UnityEngine.Object.Instantiate(settings.Prefab, root);
            EffectSlot slot = new EffectSlot { Object = instance };
            if (instance.TryGetComponent(out MeshRenderer renderer) && renderer.sharedMaterial != null &&
                renderer.sharedMaterial.HasProperty(HitLaunch))
            {
                slot.Replay = renderer;
                if (replayProperties == null)
                    replayProperties = new MaterialPropertyBlock();
            }
            else
            {
                // 保留场景切换回粒子预制体时的播放方式，避免激活与手动播放重复触发。
                slot.Particles = instance.GetComponentsInChildren<ParticleSystem>(true);
                foreach (ParticleSystem particle in slot.Particles)
                {
                    var main = particle.main;
                    main.stopAction = ParticleSystemStopAction.None;
                    main.playOnAwake = false;
                }
            }
            instance.SetActive(false);
            freeSlots.Push(slot);
        }
        root.gameObject.SetActive(true);
    }

    /// <summary>通过概率和数量检查后在命中点播放，每次重选飞星轨迹。</summary>
    public void ReportHit(Vector3 position, float unitRadius)
    {
        if (root == null || freeSlots.Count == 0)
        {
            return;
        }
        float chance = Mathf.Clamp01(settings.SpawnChance);
        if (chance <= 0f || (chance < 1f && UnityEngine.Random.value >= chance))
        {
            return;
        }
        EffectSlot slot = freeSlots.Pop();
        activeSlots.Add(slot);
        slot.RemainingTime = Mathf.Max(0.1f, settings.EffectLifetime);
        float heightOffset = settings.HeightOffset + Mathf.Max(0f, unitRadius);
        slot.Object.transform.position = position + Vector3.up * heightOffset;
        if (slot.Replay != null)
        {
            // 单独推进表现相位，不消耗战斗和触发概率使用的随机数。
            replayPhase = Mathf.Repeat(replayPhase + 0.61803399f, 1f);
            replayProperties.SetVector(HitLaunch, new Vector4(Time.time, replayPhase, 1f, 0f));
            slot.Replay.SetPropertyBlock(replayProperties);
            slot.Replay.enabled = true;
            slot.ReplayTime = ReplayDuration;
        }
        slot.Object.SetActive(true);
        if (slot.Particles != null)
            foreach (ParticleSystem particle in slot.Particles)
                particle.Play(false);
    }

    /// <summary>仅更新正在播放的实例，倒序遍历以便交换移除。</summary>
    public void ManagerUpdate(float dt)
    {
        for (int i = activeSlots.Count - 1; i >= 0; i--)
        {
            EffectSlot slot = activeSlots[i];
            // 飞星消散后停止绘制，池占用时间仍按原配置控制，以免改变触发频率。
            if (slot.ReplayTime > 0f)
            {
                slot.ReplayTime -= dt;
                if (slot.ReplayTime <= 0f)
                    slot.Replay.enabled = false;
            }
            slot.RemainingTime -= dt;
            if (slot.RemainingTime <= 0f)
            {
                Recycle(i);
            }
        }
    }

    /// <summary>实现管理器接口，受击特效无需延迟更新。</summary>
    public void ManagerLateUpdate(float dt)
    {
    }

    /// <summary>战斗重开时清空所有在场粒子。</summary>
    public void ManagerRefuse()
    {
        for (int i = activeSlots.Count - 1; i >= 0; i--)
            Recycle(i);
    }

    /// <summary>销毁战斗特效根节点并释放空闲实例引用。</summary>
    public void ManagerDestroy()
    {
        ManagerRefuse();
        if (root != null)
        {
            UnityEngine.Object.Destroy(root.gameObject);
        }
        root = null;
        freeSlots.Clear();
    }

    /// <summary>交换移除活跃项，清空粒子后归还池，下一次触发只需启动一次。</summary>
    private void Recycle(int index)
    {
        EffectSlot slot = activeSlots[index];
        int last = activeSlots.Count - 1;
        activeSlots[index] = activeSlots[last];
        activeSlots.RemoveAt(last);
        if (slot.Particles != null)
            foreach (ParticleSystem particle in slot.Particles)
                particle.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        slot.Object.SetActive(false);
        freeSlots.Push(slot);
    }
}
