using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Serialization;
using ZTools;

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

public class BattleClashEffectManager : Singleton<BattleClashEffectManager>, IManager
{
    private class EffectSlot
    {
        public GameObject Object;
        public ParticleSystem[] Particles;
        public float RemainingTime;
        public bool Active;
    }

    private readonly List<EffectSlot> slots = new List<EffectSlot>(100);
    private readonly Stack<EffectSlot> freeSlots = new Stack<EffectSlot>(100);
    private BattleClashEffectSettings settings;
    private Transform root;

    public void SetSettings(BattleClashEffectSettings config)
    {
        settings = config;
    }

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
        for (int i = 0; i < count; i++)
        {
            GameObject instance = UnityEngine.Object.Instantiate(settings.Prefab, root);
            EffectSlot slot = new EffectSlot
            {
                Object = instance,
                Particles = instance.GetComponentsInChildren<ParticleSystem>(true)
            };
            for (int j = 0; j < slot.Particles.Length; j++)
            {
                ParticleSystem.MainModule main = slot.Particles[j].main;
                main.stopAction = ParticleSystemStopAction.None;
            }
            instance.SetActive(false);
            slots.Add(slot);
            freeSlots.Push(slot);
        }
        root.gameObject.SetActive(true);
    }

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
        slot.Active = true;
        slot.RemainingTime = Mathf.Max(0.1f, settings.EffectLifetime);
        float heightOffset = settings.HeightOffset + Mathf.Max(0f, unitRadius);
        slot.Object.transform.position = position + Vector3.up * heightOffset;
        slot.Object.SetActive(true);
        for (int i = 0; i < slot.Particles.Length; i++)
        {
            slot.Particles[i].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            slot.Particles[i].Play(false);
        }
    }

    public void ManagerUpdate(float dt)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            EffectSlot slot = slots[i];
            if (!slot.Active)
            {
                continue;
            }
            slot.RemainingTime -= dt;
            if (slot.RemainingTime <= 0f)
            {
                Recycle(slot);
            }
        }
    }

    public void ManagerLateUpdate(float dt)
    {
    }

    public void ManagerRefuse()
    {
        for (int i = 0; i < slots.Count; i++)
        {
            Recycle(slots[i]);
        }
    }

    public void ManagerDestroy()
    {
        ManagerRefuse();
        if (root != null)
        {
            UnityEngine.Object.Destroy(root.gameObject);
        }
        root = null;
        slots.Clear();
        freeSlots.Clear();
    }

    private void Recycle(EffectSlot slot)
    {
        if (!slot.Active)
        {
            return;
        }
        for (int i = 0; i < slot.Particles.Length; i++)
        {
            slot.Particles[i].Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
        }
        slot.Object.SetActive(false);
        slot.Active = false;
        slot.RemainingTime = 0f;
        freeSlots.Push(slot);
    }

}
