using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>以施法位置为圆心，从内向外分批召唤援军，并只给本次出生的士兵附加技能状态。</summary>
public class CallFriendSkill : SkillLogicBase
{
    private const float SpawnEffectDuration = 2f;
    private const float SpawnWaveInterval = 0.35f;
    private static readonly char[] ParamSeparators = { ',', '|', ';', '/', ' ', '_' };
    private readonly List<(int cfgId, List<Vector3> points)> pendingSpawnWaves = new List<(int, List<Vector3>)>(3);
    private readonly Action<UnitLogicBase> onSpawned;
    private int nextSpawnWaveIndex;
    private float nextSpawnWaveTime;

    /// <summary>复用技能表的状态列表，整次召唤共用一个出生回调。</summary>
    public CallFriendSkill(UnitLogicBase ulb, SkillCfg skillCfg)
        : base(ulb, skillCfg)
    {
        if (skillCfg.buffId != null && Array.Exists(skillCfg.buffId, id => id > 0))
            onSpawned = ApplyBuffs;
    }

    /// <summary>校验所有兵种并固定出场圆心，立即生成最内圈。</summary>
    public override void OnSkillDoEffect(UnitLogicBase target, List<int> resultUnitIndexList)
    {
        if (UnitLogic == null || UnitLogic.IsDead || BattleEngine.Instance == null)
        {
            return;
        }

        ClearPendingSpawnWaves();
        if (!TryCreateSpawnWaves(UnitLogic.CurPos))
        {
            Debug.LogError($"召唤援军参数无效，格式为：兵种ID,数量;兵种ID,数量。技能={SkillCfg.id}，参数={SkillCfg.skillParam}");
            return;
        }

        SpawnNextWave(UnitLogic.TargetForward);
        if (nextSpawnWaveIndex < pendingSpawnWaves.Count)
        {
            nextSpawnWaveTime = SpawnWaveInterval;
        }
        else
        {
            ClearPendingSpawnWaves();
        }
    }

    /// <summary>按原有间隔逐圈生成，施法者死亡时取消剩余波次。</summary>
    public override void SkillUpdate(float dt)
    {
        base.SkillUpdate(dt);
        if (nextSpawnWaveIndex >= pendingSpawnWaves.Count)
        {
            return;
        }

        if (UnitLogic == null || UnitLogic.IsDead)
        {
            ClearPendingSpawnWaves();
            return;
        }

        nextSpawnWaveTime -= dt * UnitLogic.LogicRatio;
        while (nextSpawnWaveTime <= 0f && nextSpawnWaveIndex < pendingSpawnWaves.Count)
        {
            SpawnNextWave(UnitLogic.TargetForward);
            nextSpawnWaveTime += SpawnWaveInterval;
        }

        if (nextSpawnWaveIndex >= pendingSpawnWaves.Count)
        {
            ClearPendingSpawnWaves();
        }
    }

    /// <summary>按本圈的兵种和坐标出兵，出生特效沿用技能配置。</summary>
    private void SpawnNextWave(Vector3 spawnForward)
    {
        if (nextSpawnWaveIndex < 0 || nextSpawnWaveIndex >= pendingSpawnWaves.Count)
        {
            return;
        }

        var wave = pendingSpawnWaves[nextSpawnWaveIndex++];
        spawnForward.y = 0f;
        if (spawnForward.sqrMagnitude <= 0.0001f)
        {
            spawnForward = Vector3.forward;
        }
        spawnForward.Normalize();

        BattleEngine.Instance.CreateReinforcementUnits(
            wave.cfgId,
            UnitLogic.CampType,
            wave.points,
            spawnForward,
            ownerPlayer: null,
            onSpawned: onSpawned);
        PlaySpawnEffects(wave.points, spawnForward);
    }

    /// <summary>清空本次召唤的波次和计时。</summary>
    private void ClearPendingSpawnWaves()
    {
        pendingSpawnWaves.Clear();
        nextSpawnWaveIndex = 0;
        nextSpawnWaveTime = 0f;
    }

    /// <summary>单兵种沿用原三圈比例，双兵种的外圈按二比三分配剩余兵力。</summary>
    private static List<int> CreateRingCounts(int totalCount, int groupCount)
    {
        List<int> ringCounts = new List<int>(3);
        if (groupCount >= 3 || totalCount == 1)
        {
            ringCounts.Add(totalCount);
            return ringCounts;
        }
        if (groupCount == 2)
        {
            int middle = Mathf.RoundToInt(totalCount * 0.4f);
            ringCounts.Add(middle);
            ringCounts.Add(totalCount - middle);
            return ringCounts;
        }

        int firstRingCount = Mathf.Min(Mathf.Max(1, Mathf.RoundToInt(totalCount * 0.2f)), totalCount);
        ringCounts.Add(firstRingCount);
        if (totalCount == firstRingCount)
        {
            return ringCounts;
        }

        int remainingCount = totalCount - firstRingCount;
        int secondRingCount = Mathf.Min(Mathf.Max(1, Mathf.RoundToInt(totalCount * 0.3f)), remainingCount);
        ringCounts.Add(secondRingCount);
        if (remainingCount == secondRingCount)
        {
            return ringCounts;
        }

        ringCounts.Add(totalCount - firstRingCount - secondRingCount);
        return ringCounts;
    }

    /// <summary>按配置顺序从内向外分圈，前面的兵种各占一圈，最后一种填满剩余圈。</summary>
    private bool TryCreateSpawnWaves(Vector3 center)
    {
        if (string.IsNullOrWhiteSpace(SkillCfg.skillParam))
            return false;
        string[] values = SkillCfg.skillParam.Split(ParamSeparators, StringSplitOptions.RemoveEmptyEntries);
        if (values.Length == 0 || values.Length % 2 != 0)
            return false;

        var groups = new (SoliderCfg cfg, int count)[values.Length / 2];
        for (int i = 0; i < groups.Length; i++)
        {
            if (!int.TryParse(values[i * 2], out int id) || id <= 0
                || !int.TryParse(values[i * 2 + 1], out int count) || count <= 0)
                return false;
            SoliderCfg cfg = SoliderCfgConfig.Ins.SearchById(id);
            if (cfg == null || BattleDefine.IsHeroConfig(cfg))
                return false;
            groups[i] = (cfg, count);
        }

        float outerEdge = 0f;
        for (int i = 0; i < groups.Length - 1; i++)
            outerEdge = AddRing(center, groups[i].cfg, groups[i].count, outerEdge);

        var last = groups[groups.Length - 1];
        foreach (int count in CreateRingCounts(last.count, groups.Length))
            outerEdge = AddRing(center, last.cfg, count, outerEdge);
        return true;
    }

    /// <summary>根据两圈兵种的实际半径留出间隔，返回当前圈士兵的外边缘半径。</summary>
    private float AddRing(Vector3 center, SoliderCfg cfg, int count, float previousEdge)
    {
        float spacing = Mathf.Max(0.1f, cfg.radius * 2f + BattleDefine.SpawnUnitPadding);
        float radius = Mathf.Max(spacing * 1.5f, spacing * count / (2f * Mathf.PI));
        radius = Mathf.Max(radius, previousEdge + cfg.radius + BattleDefine.SpawnUnitPadding);
        pendingSpawnWaves.Add((cfg.id, CreateRingSpawnPoints(center, count, radius, pendingSpawnWaves.Count)));
        return radius + cfg.radius;
    }

    /// <summary>在水平圆周上均匀布点，相邻圈交错排列。</summary>
    private static List<Vector3> CreateRingSpawnPoints(Vector3 center, int count, float radius, int ringIndex)
    {
        List<Vector3> spawnPoints = new List<Vector3>(count);
        float angleOffset = ringIndex % 2 == 0 ? 0f : Mathf.PI / count;
        for (int i = 0; i < count; i++)
        {
            float angle = Mathf.PI * 2f * i / count + angleOffset;
            Vector3 offset = new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * radius;
            spawnPoints.Add(center + offset);
        }

        return spawnPoints;
    }

    /// <summary>在各出生点播放并定时回收召唤特效。</summary>
    private void PlaySpawnEffects(List<Vector3> spawnPoints, Vector3 spawnForward)
    {
        if (SkillCfg.startEffect == null)
        {
            return;
        }

        for (int i = 0; i < spawnPoints.Count; i++)
        {
            for (int effectIndex = 0; effectIndex < SkillCfg.startEffect.Length; effectIndex++)
            {
                string effectPath = SkillCfg.startEffect[effectIndex];
                if (string.IsNullOrWhiteSpace(effectPath))
                {
                    continue;
                }

                GameObject effect = UnitViewFactory.CreateGob(effectPath, spawnPoints[i], spawnForward);
                if (effect != null)
                {
                    effect.GetOrAddComponent<RecycleGobComponent>().SetRecycleGobTime(SpawnEffectDuration, effectPath);
                }
            }
        }
    }
}
